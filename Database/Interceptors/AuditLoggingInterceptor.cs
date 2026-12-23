using System.Security.Claims;
using System.Text.Json;
using Database.Auditing;
using Database.Outbox;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Database.Interceptors;

// The current user is read from the ambient HttpContext (a singleton accessor)
// rather than resolved from the DbContext's services: pooled contexts are built
// once from the root provider, where scoped services cannot be consumed.
internal sealed class AuditLoggingInterceptor(IHttpContextAccessor httpContextAccessor)
    : SaveChangesInterceptor
{
    /// <summary>Recorded for writes that happen with no request behind them — the outbox pump.</summary>
    private const string Anonymous = "Anonymous";

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not null)
        {
            GenerateAuditLogs(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void GenerateAuditLogs(DbContext context)
    {
        // Guid.ToString() never returns null, so an unauthenticated write has to be recognised
        // as such rather than falling back — otherwise it is recorded as the empty Guid.
        var userId = Anonymous;
        var user = httpContextAccessor.HttpContext?.User;
        if (
            user?.Identity?.IsAuthenticated == true
            && Guid.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var parsed)
        )
        {
            userId = parsed.ToString();
        }

        var timestamp = DateTimeOffset.UtcNow;

        var entries = context
            .ChangeTracker.Entries()
            .Where(e =>
                e.Entity is not AuditLog
                && e.Entity is not OutboxMessage
                && (e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            )
            .ToList();

        if (entries.Count == 0)
            return;

        var auditEntries = new List<AuditLog>();

        foreach (var entry in entries)
        {
            var changedColumns =
                entry.State == EntityState.Modified
                    ? entry
                        .Properties.Where(p => p.IsModified)
                        .Select(p => p.Metadata.Name)
                        .ToArray()
                    : [];

            var entityId =
                entry
                    .Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey())
                    ?.CurrentValue?.ToString()
                ?? "Unknown";

            var auditLog = new AuditLog
            {
                EntityName = entry.Entity.GetType().Name,
                UserId = userId,
                Timestamp = timestamp,
                Action = entry.State.ToString(),
                EntityId = entityId,

                ChangedColumns =
                    changedColumns.Length == 0
                        ? null
                        : JsonSerializer.Serialize(changedColumns, JsonOpts),
            };

            var oldValues = new Dictionary<string, object?>();
            var newValues = new Dictionary<string, object?>();

            foreach (var property in entry.Properties)
            {
                if (property.Metadata.IsPrimaryKey())
                    continue;

                string propertyName = property.Metadata.Name;

                switch (entry.State)
                {
                    case EntityState.Added:
                        newValues[propertyName] = property.CurrentValue;
                        break;

                    case EntityState.Deleted:
                        oldValues[propertyName] = property.OriginalValue;
                        break;

                    case EntityState.Modified:
                        if (property.IsModified)
                        {
                            oldValues[propertyName] = property.OriginalValue;
                            newValues[propertyName] = property.CurrentValue;
                        }
                        break;
                }
            }

            auditLog.OldValues = oldValues.Any()
                ? JsonSerializer.Serialize(oldValues, JsonOpts)
                : null;

            auditLog.NewValues = newValues.Any()
                ? JsonSerializer.Serialize(newValues, JsonOpts)
                : null;

            auditEntries.Add(auditLog);
        }

        context.Set<AuditLog>().AddRange(auditEntries);
    }
}
