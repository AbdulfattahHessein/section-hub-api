using Application.Database;
using Domain.Modules.Notifications;

namespace Application.Features.Notifications.Outbox;

/// <summary>
/// Persists durable messages for the OutboxProcessor. Messages are written with
/// the caller's SaveChanges (one unit of work — never committed alone).
/// </summary>
public sealed class OutboxWriter(IAppDbContext context) : IOutboxWriter
{
    public Task WriteAsync<T>(T payload, CancellationToken ct = default)
        where T : notnull
    {
        var message = new OutboxMessage
        {
            EventType = typeof(T).AssemblyQualifiedName!,
            Payload = OutboxJson.Serialize(payload),
        };

        context.Set<OutboxMessage>().Add(message);
        return Task.CompletedTask;
    }
}
