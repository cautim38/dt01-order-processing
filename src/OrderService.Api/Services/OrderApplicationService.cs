using Microsoft.EntityFrameworkCore;
using OrderSystem.Contracts;
using OrderSystem.Infrastructure.Data;
using OrderSystem.Infrastructure.Entities;
using OrderSystem.Infrastructure.Messaging;

namespace OrderService.Api.Services;

public sealed class OrderApplicationService(
    OrderDbContext dbContext,
    IOrderMessagePublisher publisher,
    ILogger<OrderApplicationService> logger)
{
    public static List<string> ValidateCreateRequest(CreateOrderRequest? request)
    {
        var errors = new List<string>();
        if (request is null)
        {
            errors.Add("Dữ liệu đơn hàng không được để trống.");
            return errors;
        }

        if (string.IsNullOrWhiteSpace(request.CustomerName))
        {
            errors.Add("Tên khách hàng không được để trống.");
        }

        if (string.IsNullOrWhiteSpace(request.ShippingAddress))
        {
            errors.Add("Địa chỉ giao hàng không được để trống.");
        }

        if (request.Items is null || request.Items.Count == 0)
        {
            errors.Add("Đơn hàng phải có ít nhất 1 sản phẩm.");
            return errors;
        }

        for (var i = 0; i < request.Items.Count; i++)
        {
            var item = request.Items[i];
            if (string.IsNullOrWhiteSpace(item.ProductName))
            {
                errors.Add($"Sản phẩm #{i + 1}: tên sản phẩm không được để trống.");
            }
            if (item.Quantity <= 0)
            {
                errors.Add($"Sản phẩm #{i + 1}: số lượng phải lớn hơn 0.");
            }
            if (item.UnitPrice < 0)
            {
                errors.Add($"Sản phẩm #{i + 1}: đơn giá không được âm.");
            }
        }

        return errors;
    }

    public async Task<OrderResponse> CreateOrderAsync(
        CreateOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var orderId = Guid.NewGuid();
        var orderCode = $"ORD-{now:yyyyMMdd}-{orderId.ToString("N")[..6].ToUpperInvariant()}";

        var items = request.Items.Select(i => new OrderItem
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            ProductName = i.ProductName.Trim(),
            Quantity = i.Quantity,
            UnitPrice = i.UnitPrice
        }).ToList();

        var totalAmount = items.Sum(i => i.Quantity * i.UnitPrice);

        var order = new Order
        {
            Id = orderId,
            OrderCode = orderCode,
            CustomerName = request.CustomerName.Trim(),
            ShippingAddress = request.ShippingAddress.Trim(),
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            Status = OrderStatus.Pending,
            TotalAmount = totalAmount,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Items = items
        };

        order.History.Add(new OrderStatusHistory
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            Status = OrderStatus.Pending,
            Message = "Đơn hàng đã được tiếp nhận và đưa vào hàng đợi xử lý.",
            ChangedAtUtc = now
        });

        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync(cancellationToken);

        await publisher.PublishProcessOrderAsync(
            new ProcessOrderMessage(
                order.Id,
                order.OrderCode,
                order.CustomerName,
                order.TotalAmount,
                Attempt: 1,
                EnqueuedAtUtc: now),
            cancellationToken);

        await publisher.PublishOrderStatusChangedAsync(
            new OrderStatusChangedEvent(
                order.Id,
                order.OrderCode,
                order.CustomerName,
                OrderStatus.Pending,
                OrderStatus.Pending,
                "Đơn hàng mới đã được tạo và chờ Worker xử lý.",
                order.RetryCount,
                now),
            cancellationToken);

        logger.LogInformation("Đã tạo đơn hàng {OrderCode} ({OrderId}) với tổng tiền {TotalAmount}",
            order.OrderCode, order.Id, order.TotalAmount);

        return order.ToResponse();
    }

    public async Task<List<OrderResponse>> GetOrdersAsync(CancellationToken cancellationToken = default)
    {
        var orders = await dbContext.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.History)
            .OrderByDescending(o => o.CreatedAtUtc)
            .Take(50)
            .ToListAsync(cancellationToken);

        return orders.Select(o => o.ToResponse()).ToList();
    }

    public async Task<OrderResponse?> GetOrderByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var order = await dbContext.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.History)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        return order?.ToResponse();
    }

    public async Task<(bool Found, bool InvalidState, OrderResponse? Order)> RequeueFailedOrderAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var order = await dbContext.Orders
            .Include(o => o.Items)
            .Include(o => o.History)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (order is null)
        {
            return (false, false, null);
        }

        if (order.Status != OrderStatus.Failed)
        {
            return (true, true, order.ToResponse());
        }

        var now = DateTimeOffset.UtcNow;
        var previous = order.TransitionTo(
            OrderStatus.Pending,
            "Đơn hàng được gửi lại hàng đợi để xử lý lại thủ công.",
            now);

        await dbContext.SaveChangesAsync(cancellationToken);

        await publisher.PublishProcessOrderAsync(
            new ProcessOrderMessage(
                order.Id,
                order.OrderCode,
                order.CustomerName,
                order.TotalAmount,
                Attempt: 1,
                EnqueuedAtUtc: now),
            cancellationToken);

        await publisher.PublishOrderStatusChangedAsync(
            new OrderStatusChangedEvent(
                order.Id,
                order.OrderCode,
                order.CustomerName,
                previous,
                OrderStatus.Pending,
                "Đơn hàng đã được đẩy lại hàng đợi xử lý.",
                order.RetryCount,
                now),
            cancellationToken);

        return (true, false, order.ToResponse());
    }
}
