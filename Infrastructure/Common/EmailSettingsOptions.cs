using System.ComponentModel.DataAnnotations;

namespace Infrastructure.Common;

public record EmailSettingsOptions
{
    public const string SectionName = "EmailSettings";

    [Required]
    public string SmtpServer { get; init; } = string.Empty;

    [Range(1, 65535)]
    public int SmtpPort { get; init; }

    [Required]
    public string SmtpUser { get; init; } = string.Empty;

    [Required]
    public string SmtpPass { get; init; } = string.Empty;

    [Required]
    public string FromName { get; init; } = string.Empty;

    [Required, EmailAddress]
    public string FromAddress { get; init; } = string.Empty;

    [Required, EmailAddress]
    public string SupportEmail { get; init; } = string.Empty;
}
