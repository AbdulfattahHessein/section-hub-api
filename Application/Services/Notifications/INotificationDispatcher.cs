using Domain.Modules.Notifications;

namespace Application.Services.Notifications;

/// <summary>
/// Queues an in-system notification for durable delivery through the transactional outbox.
/// Nothing is written here: the queued message is persisted by the caller's SaveChanges, so
/// the notification and the change that caused it commit together or not at all. The pump
/// then delivers it at least once — see <c>OutboxProcessor</c>.
/// </summary>
public interface INotificationDispatcher
{
    /// <summary>Queues one notification for a single recipient.</summary>
    Task NotifyAsync(
        Guid recipientUserId,
        NotificationType type,
        string title,
        string message,
        Guid? relatedEntityId = null,
        string? relatedEntityType = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Queues one message addressed to many recipients. Recipients are resolved — including
    /// their <see cref="UserNotificationSettings"/> — when the message is delivered, not now,
    /// so a preference changed in the meantime is honoured.
    /// </summary>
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
