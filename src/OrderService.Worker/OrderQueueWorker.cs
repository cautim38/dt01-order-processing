using System.Text.Json;
using OrderService.Worker.Processing;
using OrderSystem.Contracts;
using OrderSystem.Infrastructure.Messaging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace OrderService.Worker;

public sealed class OrderQueueWorker(
    IServiceScopeFactory scopeFactory,
    RabbitMqConnectionManager connectionManager,
    ILogger<OrderQueueWorker> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeLoopAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Mất kết nối RabbitMQ trong OrderService.Worker. Thử lại sau 5 giây...");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ConsumeLoopAsync(CancellationToken stoppingToken)
    {
        await using var channel = await connectionManager.CreateTopologyReadyChannelAsync(stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var message = JsonSerializer.Deserialize<ProcessOrderMessage>(ea.Body.Span, SerializerOptions);
                if (message is null)
                {
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                    return;
                }

                using var scope = scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<OrderProcessor>();
                var outcome = await processor.ProcessAsync(message, stoppingToken);

                if (outcome == OrderProcessOutcome.DeadLetter)
                {
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                }
                else
                {
                    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi không mong đợi khi xử lý message. Đưa message vào DLQ.");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: MessagingTopology.OrderProcessingQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("OrderService.Worker đang lắng nghe queue '{Queue}'.", MessagingTopology.OrderProcessingQueue);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
