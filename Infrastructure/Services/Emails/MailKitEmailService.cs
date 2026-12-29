using Application.Services.Emails;
using Infrastructure.Common;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Infrastructure.Services.Emails;

public sealed class MailKitEmailService(
    IOptions<EmailSettingsOptions> options,
    ILogger<MailKitEmailService> logger
) : IEmailService
{
    private readonly EmailSettingsOptions settings = options.Value;
    public string SupportEmail => settings.SupportEmail;

    /// <summary>
    /// The repository's own defaults are placeholders ("CHANGE_ME", empty password), and a
    /// placeholder credential is the same as none: the channel is declared but not connected.
    /// </summary>
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(settings.SmtpServer)
        && !string.IsNullOrWhiteSpace(settings.SmtpUser)
        && !string.Equals(settings.SmtpUser, "CHANGE_ME", StringComparison.Ordinal)
        && !string.IsNullOrWhiteSpace(settings.SmtpPass);

    public async Task SendAsync(
        string to,
        string subject,
        string body,
        CancellationToken ct = default
    ) => await SendAsync(to, subject, body, [], ct);

    public async Task SendAsync(
        string to,
        string subject,
        string body,
        IReadOnlyList<EmailAttachment> attachments,
        CancellationToken ct = default
    )
    {
        try
        {
            var email = new MimeMessage();
            email.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
            email.To.Add(MailboxAddress.Parse(to));
            email.Subject = subject;

            var builder = new BodyBuilder { HtmlBody = body };

            foreach (var attachment in attachments)
            {
                if (!ContentType.TryParse(attachment.ContentType, out var contentType))
                    contentType = new ContentType("application", "octet-stream");

                builder.Attachments.Add(attachment.FileName, attachment.Content, contentType);
            }

            email.Body = builder.ToMessageBody();

            using var smtp = new SmtpClient();
            await smtp.ConnectAsync(
                settings.SmtpServer,
                settings.SmtpPort,
                SecureSocketOptions.StartTls,
                ct
            );
            await smtp.AuthenticateAsync(settings.SmtpUser, settings.SmtpPass, ct);
            await smtp.SendAsync(email, ct);
            await smtp.DisconnectAsync(true, ct);

            logger.LogInformation("Email sent successfully to {To}", to);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send email to {To}", to);
            throw; // Re-throw to allow Outbox job to retry or mark as failed
        }
    }
}
