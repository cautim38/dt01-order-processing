using OrderSystem.Contracts;

namespace OrderSystem.Infrastructure.Messaging;

public interface IOrderMessagePublisher
{
    Task PublishProcessOrderAsync(ProcessOrderMessage message, CancellationToken cancellationToken = default);
    Task PublishOrderStatusChangedAsync(OrderStatusChangedEvent evt, CancellationToken cancellationToken = default);
}
