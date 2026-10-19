using Application.Common.Outbox;
using Application.Services.Notifications;
using Domain.Modules.Notifications;

namespace Application.Modules.Notifications;

/// <summary>
/// Turns a dispatch into one durable outbox message. Delivery is somebody else's problem:
/// the pump replays the message and each channel reacts to it, so this class holds no
/// database access at all and cannot disturb the caller's unit of work.
/// </summary>
public sealed class NotificationDispatcher(IOutboxWriter outbox) : INotificationDispatcher
{
    /// <summary>
    /// Recipients per queued message. There is no hard ceiling to respect — the payload column
    /// is unbounded and a large <c>IN</c> clause is legal — but one message is one transaction
    /// and one retry, so a dispatch to a whole cohort is split rather than committed and
    /// replayed as a single lump.
    /// </summary>
    private const int RecipientsPerMessage = 200;

    public Task NotifyAsync(
        Guid recipientUserId,
        NotificationType type,
        string title,
        string message,
        Guid? relatedEntityId = null,
        string? relatedEntityType = null,
        CancellationToken ct = default
    ) =>
        NotifyManyAsync(
            [recipientUserId],
            type,
            title,
            message,
            relatedEntityId,
            relatedEntityType,
            ct
        );

    public async Task NotifyManyAsync(
        IReadOnlyCollection<Guid> recipientUserIds,
        NotificationType type,
        string title,
        string message,
        Guid? relatedEntityId = null,
        string? relatedEntityType = null,
        CancellationToken ct = default
    )
    {
        var recipients = recipientUserIds.Where(id => id != Guid.Empty).Distinct().ToArray();

        if (recipients.Length == 0)
            return;

        // Written one after the other rather than in parallel: the writer touches the caller's
        // DbContext, which does not welcome concurrent use.
        foreach (var batch in recipients.Chunk(RecipientsPerMessage))
            await outbox.WriteAsync(
                new NotificationRequested(
                    batch,
                    type,
                    title,
                    message,
                    relatedEntityId,
                    relatedEntityType
                ),
                ct
            );
    }
}
