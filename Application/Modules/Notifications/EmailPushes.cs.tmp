using System.Net;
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
    private readonly List<(string To, string Subject, string Message)> _pending = [];

    public void Enqueue(string to, string subject, string message) =>
        _pending.Add((to, subject, message));

    public int Checkpoint() => _pending.Count;

    public void Rollback(int checkpoint) =>
        _pending.RemoveRange(checkpoint, _pending.Count - checkpoint);

    public async Task FlushAsync(CancellationToken ct = default)
    {
        if (_pending.Count == 0)
            return;

        foreach (var (to, subject, message) in _pending)
        {
            try
            {
                // Plain escaped paragraph: the message mixes names and free text.
                await email.SendAsync(
                    to,
                    subject,
                    $"<p>{WebUtility.HtmlEncode(message)}</p>",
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
