using Domain.Common;

namespace Domain.Modules.Notifications;

public sealed class OutboxMessage : Entity
{
    public string EventType { get; set; } = null!;
    public string Payload { get; set; } = null!;
    public OutboxStatus Status { get; set; } = OutboxStatus.Pending;
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
}
