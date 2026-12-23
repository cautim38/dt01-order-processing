using Microsoft.AspNetCore.SignalR;

namespace NotificationService.Hubs;

public sealed class OrderNotificationHub : Hub
{
    public Task JoinOrderGroup(string orderId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, $"order-{orderId}");

    public Task LeaveOrderGroup(string orderId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, $"order-{orderId}");
}
