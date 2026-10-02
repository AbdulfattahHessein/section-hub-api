using Application.Services.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Infrastructure.Services.Notifications;

public sealed class SignalRNotificationService(IHubContext<NotificationHub> hubContext)
    : INotificationService
{
    public async Task SendToUserAsync(Guid userId, object payload, CancellationToken ct = default)
    {
        await hubContext
            .Clients.User(userId.ToString())
            .SendAsync("ReceiveNotification", payload, ct);
    }

    public async Task SendToAllAsync(object payload, CancellationToken ct = default)
    {
        await hubContext.Clients.All.SendAsync("ReceiveNotification", payload, ct);
    }
}
