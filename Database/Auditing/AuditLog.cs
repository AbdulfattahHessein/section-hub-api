using Domain.Common;

namespace Database.Auditing;

internal class AuditLog : IBaseEntity<Guid>
{
    public Guid Id { get; init; }
    public string EntityName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty; // Insert, Update, Delete, SoftDelete
    public string EntityId { get; set; } = string.Empty;
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }
    public string? ChangedColumns { get; set; }
}
