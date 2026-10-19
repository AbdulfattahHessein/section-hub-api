using Application.Common.Outbox;
using Application.Services.Notifications;
using Microsoft.Extensions.Logging;

namespace Application.Modules.Notifications;

/// <summary>
/// The SignalR pushes waiting for the commit that makes their rows durable.
/// </summary>
/// <remarks>
/// The in-system channel stages here instead of sending directly, and the pump flushes once its
/// batch is committed. Pushing too early is the worse mistake of the two: a push that ran before
/// a failed commit cannot be recalled, so the recipient sees a notification that never existed —
/// and sees it again when the retry runs. Flushing late can only drop a push, and a dropped push
/// is invisible because the REST list shows the row anyway.
/// </remarks>
public sealed class NotificationPushes(
    INotificationService pushService,
    ILogger<NotificationPushes> logger
) : IOutboxAfterCommit
{
    private readonly List<(Guid UserId, NotificationDto Payload)> _pending = [];

    public void Enqueue(Guid userId, NotificationDto payload) => _pending.Add((userId, payload));

    public int Checkpoint() => _pending.Count;

    public void Rollback(int checkpoint) =>
        _pending.RemoveRange(checkpoint, _pending.Count - checkpoint);

    public async Task FlushAsync(CancellationToken ct = default)
    {
        if (_pending.Count == 0)
            return;

        foreach (var (userId, payload) in _pending)
        {
            try
            {
                await pushService.SendToUserAsync(userId, payload, ct);
            }
            catch (Exception ex)
            {
                // The row is committed either way; a failed push is healed by the REST list on
                // the recipient's next load.
                logger.LogWarning(
                    ex,
                    "SignalR push failed for notification {NotificationId} to user {UserId}",
                    payload.Id,
                    userId
                );
            }
        }

        _pending.Clear();
    }
}
