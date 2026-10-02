using MediatR;

namespace Application.Features.Notifications.Outbox;

public interface IOutboxWriter
{
    Task WriteAsync<TEvent>(TEvent @event, CancellationToken ct = default)
        where TEvent : INotification;
}
