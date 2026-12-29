using Application.Services.Emails;

namespace SectionHub.IntegrationTests.Infrastructure;

/// <summary>
/// Stands in for SMTP at the seam: records what the notification channel would have sent.
/// The channel under test is the staging and the after-commit flush, not MailKit.
/// </summary>
public sealed class RecordingEmailService : IEmailService
{
    public sealed record SentEmail(string To, string Subject, string Body);

    private readonly List<SentEmail> _sent = [];

    public IReadOnlyList<SentEmail> Sent
    {
        get
        {
            lock (_sent)
                return _sent.ToList();
        }
    }

    public string SupportEmail => "support@sectionhub.local";

    /// <summary>The tests exercise the staging and the flush, so the channel counts as wired.</summary>
    public bool IsConfigured => true;

    public Task SendAsync(
        string to,
        string subject,
        string body,
        CancellationToken ct = default
    )
    {
        lock (_sent)
            _sent.Add(new SentEmail(to, subject, body));

        return Task.CompletedTask;
    }

    public Task SendAsync(
        string to,
        string subject,
        string body,
        IReadOnlyList<EmailAttachment> attachments,
        CancellationToken ct = default
    ) => SendAsync(to, subject, body, ct);
}
