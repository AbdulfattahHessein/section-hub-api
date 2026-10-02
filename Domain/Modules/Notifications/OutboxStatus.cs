namespace Domain.Modules.Notifications;

public enum OutboxStatus
{
    Pending = 0,
    Processed = 2,
    Dead = 3,
}
