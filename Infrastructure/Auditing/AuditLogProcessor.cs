using Application.Database;
using Database.Auditing;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Auditing;

/// <summary>
/// Prunes the audit trail. The table is append-only and uncapped — one row per changed entity,
/// plus one per delivered notification — so without a sweep it only ever grows.
/// </summary>
public sealed class AuditLogProcessor(IAppDbContext context)
{
    /// <summary>
    /// Deletes the audit rows older than <paramref name="retention"/>. Runs in one statement
    /// against the <c>Timestamp</c> index, so the caller can pass a large batch size and forget
    /// about paging.
    /// </summary>
    public Task<int> CleanupAsync(TimeSpan retention, CancellationToken ct = default)
    {
        var cutoff = DateTimeOffset.UtcNow - retention;

        return context.Set<AuditLog>().Where(row => row.Timestamp < cutoff).ExecuteDeleteAsync(ct);
    }
}
