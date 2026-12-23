using OrderSystem.Contracts;
using RabbitMQ.Client;

namespace OrderSystem.Infrastructure.Messaging;

/// <summary>
/// Khởi tạo topology RabbitMQ (exchanges, queues và dead-letter queue) một cách idempotent.
/// </summary>
public static class RabbitMqTopologySetup
{
    public static async Task EnsureTopologyAsync(IChannel channel, CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(
            exchange: MessagingTopology.OrderDeadLetterExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: MessagingTopology.OrderDeadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: MessagingTopology.OrderDeadLetterQueue,
            exchange: MessagingTopology.OrderDeadLetterExchange,
            routingKey: MessagingTopology.OrderProcessingRoutingKey,
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingTopology.OrderCommandsExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        var processingQueueArgs = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = MessagingTopology.OrderDeadLetterExchange,
            ["x-dead-letter-routing-key"] = MessagingTopology.OrderProcessingRoutingKey
        };

        await channel.QueueDeclareAsync(
            queue: MessagingTopology.OrderProcessingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: processingQueueArgs,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: MessagingTopology.OrderProcessingQueue,
            exchange: MessagingTopology.OrderCommandsExchange,
            routingKey: MessagingTopology.OrderProcessingRoutingKey,
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingTopology.OrderEventsExchange,
            type: ExchangeType.Fanout,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: MessagingTopology.NotificationOrderStatusQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: MessagingTopology.NotificationOrderStatusQueue,
            exchange: MessagingTopology.OrderEventsExchange,
            routingKey: string.Empty,
            cancellationToken: cancellationToken);
    }
}
