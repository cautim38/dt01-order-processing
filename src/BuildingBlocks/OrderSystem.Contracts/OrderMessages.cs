namespace OrderSystem.Contracts;

/// <summary>
/// Lệnh gửi qua RabbitMQ để Worker xử lý đơn hàng bất đồng bộ.
/// </summary>
public sealed record ProcessOrderMessage(
    Guid OrderId,
    string OrderCode,
    string CustomerName,
    decimal TotalAmount,
    int Attempt = 1,
    DateTimeOffset EnqueuedAtUtc = default);

/// <summary>
/// Sự kiện phát khi trạng thái đơn hàng thay đổi để NotificationService đẩy realtime qua SignalR.
/// </summary>
public sealed record OrderStatusChangedEvent(
    Guid OrderId,
    string OrderCode,
    string CustomerName,
    OrderStatus PreviousStatus,
    OrderStatus NewStatus,
    string Message,
    int RetryCount,
    DateTimeOffset OccurredAtUtc);
