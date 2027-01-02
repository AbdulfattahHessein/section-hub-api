using Application.Common.Attendance;
using Application.Common.Students;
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
    EmailPushes emails,
    AttendanceSettingsStore attendanceSettings
) : INotificationHandler<NotificationRequested>
{
    public async Task Handle(NotificationRequested notification, CancellationToken ct)
    {
        var recipients = await AcceptedRecipientsAsync(notification, ct);

        if (recipients.Count == 0)
            return;

        var rows = new List<Notification>(recipients.Count);

        // A sign-in is a record, not news: one row per person per day that counts itself, instead
        // of a row per login. Yesterday's row is history and stays where it is.
        var signInDayStart = notification.Type == NotificationType.Login ? LocalDayStart() : default;

        foreach (var id in recipients)
        {
            if (notification.Type == NotificationType.Login)
            {
                var today = await context
                    .Notifications.Where(n =>
                        n.UserId == id
                        && n.Type == NotificationType.Login
                        && n.CreatedAtUtc >= signInDayStart
                    )
                    .OrderByDescending(n => n.CreatedAtUtc)
                    .FirstOrDefaultAsync(ct);

                if (today is not null)
                {
                    today.Bump();
                    rows.Add(today);
                    continue;
                }
            }

            var (title, message) =
                notification.Type == NotificationType.Login
                    ? Notification.LoginSummary(1)
                    : (notification.Title, notification.Message);

            var row = Notification.Create(
                id,
                notification.Type,
                title,
                message,
                notification.RelatedEntityId,
                notification.RelatedEntityType
            );

            context.Notifications.Add(row);
            rows.Add(row);
        }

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
    /// Midnight of the day the reader is living in, not UTC's: a sign-in at one in the morning
    /// belongs to the evening it followed, not to a fresh row.
    /// </summary>
    private static DateTimeOffset LocalDayStart()
    {
        var today = DateTime.Today;
        return new DateTimeOffset(today, TimeZoneInfo.Local.GetUtcOffset(today));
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

        // The absence channel can be stopped for the whole installation without touching
        // anyone's own switch: the in-system row is the record, the mailbox is a copy.
        if (
            notification.Type == NotificationType.Attendance
            && !(await attendanceSettings.GetAsync(ct)).EmailNotificationsEnabled
        )
            return;

        var chosen = settings
            .Where(x => subscribed.Contains(x.UserId))
            .ToDictionary(x => x.UserId, x => x.NotificationEmail);

        var accounts = await context
            .Users.Where(u => subscribed.Contains(u.Id) && u.IsActive)
            .Select(u => new { u.Id, u.Email })
            .ToListAsync(ct);

        foreach (var account in accounts)
        {
            var address = chosen.GetValueOrDefault(account.Id);

            // Fall back to the login address only when it is a real mailbox. A generated
            // code@sectionhub.local login is a placeholder: sending there would be a bounce,
            // and a silent failure that looks like a working channel.
            if (string.IsNullOrWhiteSpace(address))
                address = IsDeliverable(account.Email) ? account.Email : null;

            if (string.IsNullOrWhiteSpace(address))
                continue;

            emails.Enqueue(address, notification.Title, notification.Message);
        }
    }

    /// <summary>
    /// Whether an address is a real mailbox rather than the import's generated placeholder.
    /// </summary>
    private static bool IsDeliverable(string? address) =>
        !string.IsNullOrWhiteSpace(address)
        && !address.Trim()
            .EndsWith("@" + StudentRoster.EmailDomain, StringComparison.OrdinalIgnoreCase);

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
