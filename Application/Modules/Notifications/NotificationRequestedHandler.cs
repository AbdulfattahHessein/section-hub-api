using Application.Database;
using Domain.Modules.Notifications;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Notifications;

/// <summary>
/// The in-system delivery channel: turns one queued <see cref="NotificationRequested"/> into
/// rows and stages the pushes that announce them.
/// </summary>
/// <remarks>
/// It runs inside the outbox pump, which commits the new rows together with the queue's
/// bookkeeping — so a crash replays the message instead of losing it. It stages no push before
/// that commit: the pushes wait in <see cref="NotificationPushes"/> until the pump says the
/// rows are durable.
/// </remarks>
public sealed class NotificationRequestedHandler(
    IAppDbContext context,
    NotificationPushes pushes,
    EmailPushes emails
) : INotificationHandler<NotificationRequested>
{
    public async Task Handle(NotificationRequested notification, CancellationToken ct)
    {
        var recipients = await AcceptedRecipientsAsync(notification, ct);

        if (recipients.Count == 0)
            return;

        var rows = recipients
            .Select(id =>
                Notification.Create(
                    id,
                    notification.Type,
                    notification.Title,
                    notification.Message,
                    notification.RelatedEntityId,
                    notification.RelatedEntityType
                )
            )
            .ToList();

        context.Notifications.AddRange(rows);

        // No SaveChangesAsync on purpose: the pump owns the transaction, so these rows are
        // written in the same commit as the message's Processed status.
        foreach (var row in rows)
            pushes.Enqueue(
                row.UserId,
                new NotificationDto(
                    row.Id,
                    row.Type,
                    row.Title,
                    row.Message,
                    row.RelatedEntityId,
                    row.RelatedEntityType,
                    null, // Route is resolved on the client side.
                    row.IsRead,
                    row.CreatedAtUtc
                )
            );

        await StageEmailsAsync(notification, recipients, ct);
    }

    /// <summary>
    /// Email is a second reaction to the same intent: only recipients who left the channel on
    /// get one, and it is staged rather than sent so nothing leaves before the batch commits.
    /// </summary>
    private async Task StageEmailsAsync(
        NotificationRequested notification,
        List<Guid> recipients,
        CancellationToken ct
    )
    {
        var settings = await context
            .UserNotificationSettings.Where(x => recipients.Contains(x.UserId))
            .AsNoTracking()
            .ToListAsync(ct);

        var subscribed = settings
            .Where(x => x.AcceptsViaEmail(notification.Type))
            .Select(x => x.UserId)
            .ToHashSet();

        if (subscribed.Count == 0)
            return;

        var addresses = await context
            .Users.Where(u => subscribed.Contains(u.Id) && u.IsActive)
            .Select(u => new { u.Id, u.Email })
            .ToListAsync(ct);

        foreach (var address in addresses)
            emails.Enqueue(address.Email, notification.Title, notification.Message);
    }

    /// <summary>
    /// Drops the recipients who muted this category. Rows are sparse, so a recipient with no
    /// settings row accepts the defaults — only users who explicitly opted out are filtered.
    /// </summary>
    private async Task<List<Guid>> AcceptedRecipientsAsync(
        NotificationRequested notification,
        CancellationToken ct
    )
    {
        var recipients = notification
            .RecipientUserIds.Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        // Login and System cannot be muted, so they never need the lookup.
        if (
            recipients.Count == 0
            || notification.Type is NotificationType.Login or NotificationType.System
        )
            return recipients;

        var settings = await context
            .UserNotificationSettings.Where(x => recipients.Contains(x.UserId))
            .AsNoTracking()
            .ToListAsync(ct);

        var muted = settings
            .Where(x => !x.Accepts(notification.Type))
            .Select(x => x.UserId)
            .ToHashSet();

        return recipients.Where(id => !muted.Contains(id)).ToList();
    }
}
