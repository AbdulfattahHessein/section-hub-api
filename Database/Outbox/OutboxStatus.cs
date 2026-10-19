namespace Database.Outbox;

public enum OutboxStatus
{
    Pending = 0,
    Processed = 1,
    Dead = 2,
}
