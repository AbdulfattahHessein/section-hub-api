using Domain.Common;

namespace Domain.Modules.Identity;

/// <summary>
/// The long-lived half of a session: a random credential that mints a new short
/// access token. Stored only as a hash, rotated on every use, and revocable - a
/// rotated token that comes back is treated as theft and kills its whole family.
/// </summary>
public sealed partial class RefreshToken : Entity
{
    public Guid UserId { get; set; }
    public required string TokenHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>The token this one was rotated into, when it was used.</summary>
    public string? ReplacedByHash { get; set; }

    public User User { get; set; } = null!;

    public bool IsActive => RevokedAt is null && ExpiresAt > DateTimeOffset.UtcNow;

    public static class Errors
    {
        public static Error Invalid() =>
            new UnauthorizedError(
                $"{nameof(RefreshToken)}.Invalid",
                "جلسة الدخول منتهية أو ملغاة — سجّل الدخول من جديد."
            );
    }
}
