namespace Application.Services.Emails;

public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

public interface IEmailService
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct = default);
    Task SendAsync(
        string to,
        string subject,
        string body,
        IReadOnlyList<EmailAttachment> attachments,
        CancellationToken ct = default
    );
    string SupportEmail { get; }

    /// <summary>
    /// Whether a mail can actually leave: the server, the sender and a credential are all set.
    /// The settings screen and the switches both read this one answer, so a screen can never
    /// offer a channel the deployment cannot deliver.
    /// </summary>
    bool IsConfigured { get; }
}
