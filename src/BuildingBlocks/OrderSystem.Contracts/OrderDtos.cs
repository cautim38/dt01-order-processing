namespace OrderSystem.Contracts;

public sealed record OrderItemRequest(
    string ProductName,
    int Quantity,
    decimal UnitPrice);

public sealed record CreateOrderRequest(
    string CustomerName,
    string ShippingAddress,
    List<OrderItemRequest> Items,
    string? Note = null);

public sealed record OrderItemResponse(
    Guid Id,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record OrderStatusHistoryResponse(
    Guid Id,
    OrderStatus Status,
    string Message,
    DateTimeOffset ChangedAtUtc);

public sealed record OrderResponse(
    Guid Id,
    string OrderCode,
    string CustomerName,
    string ShippingAddress,
    string? Note,
    OrderStatus Status,
    decimal TotalAmount,
    int RetryCount,
    string? FailureReason,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    List<OrderItemResponse> Items,
    List<OrderStatusHistoryResponse> History);
