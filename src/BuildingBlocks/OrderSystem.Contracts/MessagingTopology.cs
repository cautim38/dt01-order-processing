namespace OrderSystem.Contracts;

/// <summary>
/// Định nghĩa tên Exchange, Queue, Routing Key và Dead-Letter dùng chung giữa các service.
/// </summary>
public static class MessagingTopology
{
    public const string OrderCommandsExchange = "order.commands";
    public const string OrderProcessingQueue = "order.processing";
    public const string OrderProcessingRoutingKey = "order.process";

    public const string OrderDeadLetterExchange = "order.dlx";
    public const string OrderDeadLetterQueue = "order.processing.dlq";

    public const string OrderEventsExchange = "order.events";
    public const string NotificationOrderStatusQueue = "notification.order-status";
}
