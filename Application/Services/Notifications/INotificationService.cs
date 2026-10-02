namespace Application.Services.Notifications;

public interface INotificationService
{
    Task SendToUserAsync(Guid userId, object payload, CancellationToken ct = default);
    Task SendToAllAsync(object payload, CancellationToken ct = default);
}
