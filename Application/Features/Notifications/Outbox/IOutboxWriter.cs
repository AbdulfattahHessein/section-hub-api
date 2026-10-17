namespace Application.Features.Notifications.Outbox;

public interface IOutboxWriter
{
    /// <summary>Queues a durable message; persisted on the caller's next SaveChanges.</summary>
    Task WriteAsync<T>(T payload, CancellationToken ct = default) where T : notnull;
}
