using Application.Authentication;
using Database.Auditing;
using Domain.Common;
using Domain.Modules.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Text.Json;

namespace Database.Interceptors;

internal sealed class AuditLoggingInterceptor : SaveChangesInterceptor
{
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

    private static void GenerateAuditLogs(DbContext context)
    {
        var userId = "Anonymous";
        try
        {
            var userAccessor = context.GetService<IUserContext>();
            userId = userAccessor.UserId.ToString() ?? "Anonymous";
        }
        catch
        {
            userId = "Anonymous";
        }

        var timestamp = DateTimeOffset.UtcNow;

        var entries = context
            .ChangeTracker.Entries()
            .Where(e =>
                e.Entity is not AuditLog
                && e.Entity is not OutboxMessage
                && ( e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted )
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
                            // Detect Soft Delete from your BaseEntity
                            if (
                                propertyName == nameof(ISoftDeletable.DeletedAtUtc)
                                && property.CurrentValue is true
                            )
                            {
                                auditLog.Action = "SoftDelete";
                            }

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
