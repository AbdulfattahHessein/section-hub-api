using System.Text.Json;
using Application.Database;
using Domain.Modules.Notifications;
using MediatR;

namespace Application.Features.Notifications.Outbox;

public sealed class OutboxWriter(IAppDbContext context) : IOutboxWriter
{
    public Task WriteAsync<TEvent>(TEvent @event, CancellationToken ct = default)
        where TEvent : INotification
    {
        var message = new OutboxMessage
        {
            EventType = typeof(TEvent).AssemblyQualifiedName!,
            Payload = JsonSerializer.Serialize(@event, OutboxJson.Options),
        };

        context.Set<OutboxMessage>().Add(message);

        return Task.CompletedTask;
    }
}
