using System.Text.Json;
using OrderSystem.Contracts;
using RabbitMQ.Client;

namespace OrderSystem.Infrastructure.Messaging;

public sealed class RabbitMqOrderMessagePublisher(RabbitMqConnectionManager connectionManager)
    : IOrderMessagePublisher
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public Task PublishProcessOrderAsync(
        ProcessOrderMessage message,
        CancellationToken cancellationToken = default) =>
        PublishJsonAsync(
            MessagingTopology.OrderCommandsExchange,
            MessagingTopology.OrderProcessingRoutingKey,
            message,
            cancellationToken);

    public Task PublishOrderStatusChangedAsync(
        OrderStatusChangedEvent evt,
        CancellationToken cancellationToken = default) =>
        PublishJsonAsync(
            MessagingTopology.OrderEventsExchange,
            string.Empty,
            evt,
            cancellationToken);

    private async Task PublishJsonAsync<T>(
        string exchange,
        string routingKey,
        T payload,
        CancellationToken cancellationToken)
    {
        await using var channel = await connectionManager.CreateTopologyReadyChannelAsync(cancellationToken);
        var body = JsonSerializer.SerializeToUtf8Bytes(payload, SerializerOptions);
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }
}
