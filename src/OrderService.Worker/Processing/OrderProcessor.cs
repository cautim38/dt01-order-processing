using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OrderSystem.Contracts;
using OrderSystem.Infrastructure.Data;
using OrderSystem.Infrastructure.Entities;
using OrderSystem.Infrastructure.Messaging;

namespace OrderService.Worker.Processing;

public sealed class OrderProcessingOptions
{
    public const string SectionName = "OrderProcessing";
    public int ProcessingDelayMs { get; set; } = 1200;
    public int MaxRetries { get; set; } = 3;
}

public enum OrderProcessOutcome
{
    Completed,
    SkippedIdempotent,
    NotFound,
    Retry,
    DeadLetter
}

public sealed class OrderProcessor(
    OrderDbContext dbContext,
    IOrderMessagePublisher publisher,
    IOptions<OrderProcessingOptions> options,
    ILogger<OrderProcessor> logger)
{
    private readonly OrderProcessingOptions _options = options.Value;

    public async Task<OrderProcessOutcome> ProcessAsync(
        ProcessOrderMessage message,
        CancellationToken cancellationToken = default)
    {
        var order = await dbContext.Orders
            .Include(o => o.History)
            .FirstOrDefaultAsync(o => o.Id == message.OrderId, cancellationToken);

        if (order is null)
        {
            logger.LogWarning("Không tìm thấy đơn hàng {OrderId} trong CSDL.", message.OrderId);
            return OrderProcessOutcome.NotFound;
        }

        // Idempotency guard: bỏ qua nếu đơn hàng đã kết thúc vòng đời.
        if (order.Status is OrderStatus.Completed or OrderStatus.Failed)
        {
            logger.LogInformation(
                "Bỏ qua message trùng lặp cho đơn {OrderCode} vì đã ở trạng thái {Status}.",
                order.OrderCode, order.Status);
            return OrderProcessOutcome.SkippedIdempotent;
        }

        await TransitionAndPublishAsync(
            order,
            OrderStatus.Processing,
            $"Worker đang xử lý đơn hàng (lần thử #{message.Attempt}).",
            cancellationToken);

        if (_options.ProcessingDelayMs > 0)
        {
            await Task.Delay(_options.ProcessingDelayMs, cancellationToken);
        }

        if (ContainsKeyword(order.CustomerName, "[transient]") && message.Attempt == 1)
        {
            return await HandleTransientFailureAsync(order, message, cancellationToken);
        }

        if (ContainsKeyword(order.CustomerName, "fail"))
        {
            await TransitionAndPublishAsync(
                order,
                OrderStatus.Failed,
                "Xử lý đơn hàng thất bại theo kịch bản kiểm tra lỗi nghiệp vụ (chuyển vào DLQ).",
                cancellationToken);

            logger.LogWarning("Đơn hàng {OrderCode} thất bại, chuyển sang DLQ.", order.OrderCode);
            return OrderProcessOutcome.DeadLetter;
        }

        await TransitionAndPublishAsync(
            order,
            OrderStatus.Completed,
            "Đơn hàng đã được xác nhận thanh toán và hoàn tất xử lý.",
            cancellationToken);

        logger.LogInformation("Đơn hàng {OrderCode} hoàn tất xử lý.", order.OrderCode);
        return OrderProcessOutcome.Completed;
    }

    private async Task<OrderProcessOutcome> HandleTransientFailureAsync(
        Order order,
        ProcessOrderMessage message,
        CancellationToken cancellationToken)
    {
        order.RetryCount++;
        if (message.Attempt >= _options.MaxRetries)
        {
            await TransitionAndPublishAsync(
                order,
                OrderStatus.Failed,
                $"Vượt quá số lần thử lại tối đa ({_options.MaxRetries}).",
                cancellationToken);
            return OrderProcessOutcome.DeadLetter;
        }

        await TransitionAndPublishAsync(
            order,
            OrderStatus.Pending,
            $"Lỗi kết nối tạm thời ở lần thử #{message.Attempt}. Hệ thống tự động đẩy lại hàng đợi để thử lại.",
            cancellationToken);

        await publisher.PublishProcessOrderAsync(
            message with
            {
                Attempt = message.Attempt + 1,
                EnqueuedAtUtc = DateTimeOffset.UtcNow
            },
            cancellationToken);

        logger.LogWarning(
            "Đơn hàng {OrderCode} gặp lỗi tạm thời ở lần thử #{Attempt}, đã requeue lần #{NextAttempt}.",
            order.OrderCode, message.Attempt, message.Attempt + 1);

        return OrderProcessOutcome.Retry;
    }

    private async Task TransitionAndPublishAsync(
        Order order,
        OrderStatus nextStatus,
        string message,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var previousStatus = order.TransitionTo(nextStatus, message, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        await publisher.PublishOrderStatusChangedAsync(
            new OrderStatusChangedEvent(
                order.Id,
                order.OrderCode,
                order.CustomerName,
                previousStatus,
                nextStatus,
                message,
                order.RetryCount,
                now),
            cancellationToken);
    }

    private static bool ContainsKeyword(string source, string keyword) =>
        source.Contains(keyword, StringComparison.OrdinalIgnoreCase);
}
