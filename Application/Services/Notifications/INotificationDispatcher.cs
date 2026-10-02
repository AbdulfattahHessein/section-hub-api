using Domain.Modules.Notifications;

namespace Application.Services.Notifications;

/// <summary>
/// Persists an in-system notification and pushes it to the recipient over SignalR.
/// Applies the recipient's <see cref="UserNotificationSettings"/> before doing so.
/// </summary>
public interface INotificationDispatcher
{
    Task NotifyAsync(
        Guid recipientUserId,
        NotificationType type,
        string title,
        string message,
        Guid? relatedEntityId = null,
        string? relatedEntityType = null,
        CancellationToken ct = default
    );

    Task NotifyManyAsync(
        IReadOnlyCollection<Guid> recipientUserIds,
        NotificationType type,
        string title,
        string message,
        Guid? relatedEntityId = null,
        string? relatedEntityType = null,
        CancellationToken ct = default
    );
}
