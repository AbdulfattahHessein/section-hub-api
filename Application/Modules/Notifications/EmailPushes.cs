using Application.Common.Outbox;
using Application.Services.Emails;
using Microsoft.Extensions.Logging;

namespace Application.Modules.Notifications;

/// <summary>
/// The notification emails waiting for the commit that makes their rows durable.
/// </summary>
/// <remarks>
/// Same contract as <see cref="NotificationPushes"/>, for the same reason: an email cannot be
/// recalled, so it is sent only after the batch is saved. Delivery is best effort - the
/// in-system row is the record, and an unreachable SMTP server must not fail a pump whose batch
/// is already committed.
/// </remarks>
public sealed class EmailPushes(IEmailService email, ILogger<EmailPushes> logger)
    : IOutboxAfterCommit
{
    private readonly List<(string To, string Title, string Message)> _pending = [];

    public void Enqueue(string to, string title, string message) =>
        _pending.Add((to, title, message));

    public int Checkpoint() => _pending.Count;

    public void Rollback(int checkpoint) =>
        _pending.RemoveRange(checkpoint, _pending.Count - checkpoint);

    public async Task FlushAsync(CancellationToken ct = default)
    {
        if (_pending.Count == 0)
            return;

        foreach (var (to, title, message) in _pending)
        {
            try
            {
                // One wrapper for every notice: Arabic, right to left, under the faculty's name.
                // The subject stays the notification's own title, which is what the recipient
                // sees in a list of mail.
                await email.SendAsync(
                    to,
                    title,
                    NotificationEmailTemplate.Render(title, message),
                    ct
                );
            }
            catch (Exception ex)
            {
                // The row is committed; the mailbox is a second copy, not the record.
                logger.LogWarning(ex, "Notification email failed for {To}", to);
            }
        }

        _pending.Clear();
    }
}
