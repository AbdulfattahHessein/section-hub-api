using System.Threading.RateLimiting;

namespace Infrastructure.Security;

/// <summary>
/// Per-account throttle for credential endpoints.
/// The middleware "login" policy can only key on the connection, and a campus puts
/// every user behind one NAT address — so an IP window locked out the whole building
/// while barely slowing an attacker. This keys on the account being attempted, so one
/// user's fumbles never cost their colleagues. The IP ceiling stays as a second line
/// against a spray from a single machine.
/// </summary>
public sealed class LoginAttemptLimiter : IDisposable
{
    /// <summary>Attempts allowed per account inside one window.</summary>
    public const int PermitLimit = 5;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly PartitionedRateLimiter<string> _limiter =
        PartitionedRateLimiter.Create<string, string>(key =>
            RateLimitPartition.GetFixedWindowLimiter(
                key,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = PermitLimit,
                    Window = Window,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0,
                }
            )
        );

    /// <summary>True when the attempt may proceed; false means answer 429.</summary>
    public bool TryAcquire(string? account)
    {
        var key = string.IsNullOrWhiteSpace(account)
            ? "anonymous"
            : account.Trim().ToLowerInvariant();

        using var lease = _limiter.AttemptAcquire(key);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
