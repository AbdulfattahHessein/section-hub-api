using Domain.Common;

namespace Database.Auditing;

public class AuditLog : IBaseEntity<Guid>
{
    public Guid Id { get; init; }
    public string EntityName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty; // Insert, Update, Delete
    public string EntityId { get; set; } = string.Empty;
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }
    public string? ChangedColumns { get; set; }

    /// <summary>
    /// Why the change was made, when the writer supplied one. A grade change is required to
    /// carry a reason; other writes simply leave this empty.
    /// </summary>
    public string? Reason { get; set; }
}
