using System.ComponentModel.DataAnnotations;

namespace Infrastructure.Common;

public record JwtSettingsOptions
{
    public const string SectionName = "JwtSettings";

    [Required, MinLength(32)]
    public string Secret { get; init; } = string.Empty;

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    [Range(1, 525600)]
    public int ExpiryMinutes { get; init; }

    /// <summary>How long a refresh token lives; each use rotates it.</summary>
    [Range(1, 365)]
    public int RefreshTokenDays { get; init; } = 14;
}
