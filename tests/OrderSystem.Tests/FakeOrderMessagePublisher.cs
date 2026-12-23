using OrderSystem.Contracts;
using OrderSystem.Infrastructure.Messaging;

namespace OrderSystem.Tests;

internal sealed class FakeOrderMessagePublisher : IOrderMessagePublisher
{
    public List<ProcessOrderMessage> ProcessMessages { get; } = [];
    public List<OrderStatusChangedEvent> StatusEvents { get; } = [];

    public Task PublishProcessOrderAsync(
        ProcessOrderMessage message,
        CancellationToken cancellationToken = default)
    {
        ProcessMessages.Add(message);
        return Task.CompletedTask;
    }

    public Task PublishOrderStatusChangedAsync(
        OrderStatusChangedEvent evt,
        CancellationToken cancellationToken = default)
    {
        StatusEvents.Add(evt);
        return Task.CompletedTask;
    }
}
