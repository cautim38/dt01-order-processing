using OrderSystem.Contracts;

namespace OrderSystem.Infrastructure.Entities;

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string OrderCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string ShippingAddress { get; set; } = string.Empty;
    public string? Note { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public decimal TotalAmount { get; set; }
    public int RetryCount { get; set; }
    public string? FailureReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public List<OrderItem> Items { get; set; } = [];
    public List<OrderStatusHistory> History { get; set; } = [];

    /// <summary>
    /// Cập nhật trạng thái đơn hàng và ghi nhận lịch sử chuyển trạng thái.
    /// </summary>
    public OrderStatus TransitionTo(OrderStatus nextStatus, string message, DateTimeOffset? timestamp = null)
    {
        var previous = Status;
        var now = timestamp ?? DateTimeOffset.UtcNow;
        Status = nextStatus;
        UpdatedAtUtc = now;

        if (nextStatus != OrderStatus.Failed)
        {
            FailureReason = null;
        }
        else
        {
            FailureReason = message;
        }

        History.Add(new OrderStatusHistory
        {
            Id = Guid.NewGuid(),
            OrderId = Id,
            Status = nextStatus,
            Message = message,
            ChangedAtUtc = now
        });

        return previous;
    }

    public OrderResponse ToResponse() => new(
        Id,
        OrderCode,
        CustomerName,
        ShippingAddress,
        Note,
        Status,
        TotalAmount,
        RetryCount,
        FailureReason,
        CreatedAtUtc,
        UpdatedAtUtc,
        Items.Select(i => new OrderItemResponse(
            i.Id,
            i.ProductName,
            i.Quantity,
            i.UnitPrice,
            i.Quantity * i.UnitPrice)).ToList(),
        History.OrderBy(h => h.ChangedAtUtc)
            .Select(h => new OrderStatusHistoryResponse(h.Id, h.Status, h.Message, h.ChangedAtUtc))
            .ToList());
}

public class OrderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public Order? Order { get; set; }
}

public class OrderStatusHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public OrderStatus Status { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTimeOffset ChangedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Order? Order { get; set; }
}
