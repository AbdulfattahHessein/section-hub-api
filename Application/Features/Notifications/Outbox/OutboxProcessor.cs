using Application.Database;
using Domain.Modules.Notifications;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Application.Features.Notifications.Outbox;

/// <summary>
/// Pumps outbox messages: every payload is a serialized MediatR INotification
/// (EventType stores its assembly-qualified name) and is dispatched exactly
/// like an in-process publish. At-least-once semantics — a message is marked
/// Processed only after its handler succeeds; repeated failures park it Dead.
/// </summary>
public sealed class OutboxProcessor(
    IAppDbContext context,
    IPublisher publisher,
    ILogger<OutboxProcessor> logger
)
{
    public const int BatchSize = 20;
    private const int MaxRetries = 5;

    public async Task<int> ProcessPendingAsync(CancellationToken ct = default)
    {
        var messages = await context
            .Set<OutboxMessage>()
            .Where(m => m.Status == OutboxStatus.Pending && m.RetryCount < MaxRetries)
            .OrderBy(m => m.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        foreach (var message in messages)
        {
            try
            {
                var eventType = Type.GetType(message.EventType, throwOnError: false);
                if (eventType is null)
                    throw new InvalidOperationException(
                        $"Unknown event type '{message.EventType}'."
                    );

                var payload = OutboxJson.Deserialize(message.Payload, eventType);
                if (payload is not INotification notification)
                    throw new InvalidOperationException(
                        $"'{message.EventType}' is not a MediatR notification."
                    );

                await publisher.Publish(notification, ct);

                message.Status = OutboxStatus.Processed;
                message.ProcessedAt = DateTimeOffset.UtcNow;
                message.LastError = null;
            }
            catch (Exception ex)
            {
                message.RetryCount++;
                message.LastError =
                    ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;

                if (message.RetryCount >= MaxRetries)
                    message.Status = OutboxStatus.Dead;

                logger.LogWarning(ex, "Outbox message {MessageId} failed", message.Id);
            }
        }

        // One commit for the whole batch (per-message saves were a choke point).
        await context.SaveChangesAsync(ct);

        return messages.Count(m => m.Status == OutboxStatus.Processed);
    }

    public async Task<int> CleanupAsync(
        TimeSpan processedRetention,
        TimeSpan deadRetention,
        CancellationToken ct = default
    )
    {
        var now = DateTimeOffset.UtcNow;

        var deleted = await context
            .Set<OutboxMessage>()
            .Where(m =>
                (
                    m.Status == OutboxStatus.Processed
                    && m.ProcessedAt < now - processedRetention
                )
                || (m.Status == OutboxStatus.Dead && m.CreatedAt < now - deadRetention)
            )
            .ExecuteDeleteAsync(ct);

        return deleted;
    }
}
