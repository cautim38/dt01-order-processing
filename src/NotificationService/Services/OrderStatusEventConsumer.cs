using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using NotificationService.Hubs;
using OrderSystem.Contracts;
using OrderSystem.Infrastructure.Messaging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace NotificationService.Services;

public sealed class OrderStatusEventConsumer(
    RabbitMqConnectionManager connectionManager,
    IHubContext<OrderNotificationHub> hubContext,
    ILogger<OrderStatusEventConsumer> logger) : BackgroundService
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
                logger.LogError(ex, "Mất kết nối RabbitMQ trong NotificationService. Thử lại sau 5 giây...");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ConsumeLoopAsync(CancellationToken stoppingToken)
    {
        await using var channel = await connectionManager.CreateTopologyReadyChannelAsync(stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var evt = JsonSerializer.Deserialize<OrderStatusChangedEvent>(ea.Body.Span, SerializerOptions);
                if (evt is not null)
                {
                    await hubContext.Clients.All.SendAsync("OrderStatusChanged", evt, stoppingToken);
                    await hubContext.Clients.Group($"order-{evt.OrderId}")
                        .SendAsync("OrderStatusChanged", evt, stoppingToken);

                    logger.LogInformation(
                        "Đã đẩy thông báo SignalR: {OrderCode} {Prev} -> {Next}",
                        evt.OrderCode, evt.PreviousStatus, evt.NewStatus);
                }

                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi khi đẩy thông báo SignalR.");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: MessagingTopology.NotificationOrderStatusQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("NotificationService đang lắng nghe queue '{Queue}'.", MessagingTopology.NotificationOrderStatusQueue);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
