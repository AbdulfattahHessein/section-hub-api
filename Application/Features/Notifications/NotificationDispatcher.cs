using Application.Database;
using Application.Services.Notifications;
using Domain.Modules.Notifications;
using Domain.Notifications;
using Microsoft.Extensions.Logging;

namespace Application.Features.Notifications;

public sealed class NotificationDispatcher(
    IAppDbContext context,
    INotificationService pushService,
    ILogger<NotificationDispatcher> logger
) : INotificationDispatcher
{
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
        var recipients = recipientUserIds.Where(id => id != Guid.Empty).Distinct().ToList();

        if (recipients.Count == 0)
            return;

        var notifications = recipients
            .Select(id =>
                Notification.Create(id, type, title, message, relatedEntityId, relatedEntityType)
            )
            .ToList();

        context.Notifications.AddRange(notifications);

        await context.SaveChangesAsync(ct);

        foreach (var notification in notifications)
        {
            var payload = new NotificationDto(
                notification.Id,
                notification.Type,
                notification.Title,
                notification.Message,
                notification.RelatedEntityId,
                notification.RelatedEntityType,
                null, // Route is resolved on the client side.
                notification.IsRead,
                notification.CreatedAtUtc
            );

            try
            {
                await pushService.SendToUserAsync(notification.UserId, payload, ct);
            }
            catch (Exception ex)
            {
                // The row is persisted; a failed push is healed by the REST list on next load.
                logger.LogWarning(
                    ex,
                    "SignalR push failed for notification {NotificationId} to user {UserId}",
                    notification.Id,
                    notification.UserId
                );
            }
        }
    }
}
