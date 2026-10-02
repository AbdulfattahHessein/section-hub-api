using Application.Database;
using Domain.Modules.Notifications;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace Application.Features.Notifications.Outbox;

public sealed class OutboxProcessor(
    IAppDbContext context,
    IMediator mediator,
    ILogger<OutboxProcessor> logger
)
{
    public const int MaxAttempts = 5;

    public async Task<int> ProcessBatchAsync(int batchSize, CancellationToken ct)
    {
        // Single sequential worker: no claiming needed. Each message is persisted
        // right after it is processed (line below), so a crash only replays the
        // in-flight message (at-least-once), which notifications tolerate.
        var messages = await context
            .Set<OutboxMessage>()
            .Where(m => m.Status == OutboxStatus.Pending)
            .OrderBy(m => m.CreatedAt)
            .Take(batchSize)
            .ToListAsync(ct);

        if (messages.Count == 0)
            return 0;

        foreach (var message in messages)
        {
            try
            {
                var type = Type.GetType(message.EventType);

                if (type is null)
                {
                    message.Status = OutboxStatus.Dead;
                    message.LastError = "Unknown event type";
                }
                else
                {
                    var @event = (INotification)
                        JsonSerializer.Deserialize(message.Payload, type, OutboxJson.Options)!;
                    await mediator.Publish(@event, ct);
                    message.Status = OutboxStatus.Processed;
                    message.ProcessedAt = DateTimeOffset.UtcNow;
                }
            }
            catch (Exception ex)
            {
                message.RetryCount++;
                message.LastError = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;

                if (message.RetryCount >= MaxAttempts)
                {
                    message.Status = OutboxStatus.Dead;
                    message.ProcessedAt = DateTimeOffset.UtcNow;
                    logger.LogError(
                        ex,
                        "Outbox message {OutboxMessageId} failed after {RetryCount} attempts, marked Dead",
                        message.Id,
                        message.RetryCount
                    );
                }
            }

            await context.SaveChangesAsync(ct);
        }

        return messages.Count(m => m.Status == OutboxStatus.Processed);
    }

    public async Task<int> CleanupAsync(
        TimeSpan processedRetention,
        TimeSpan deadRetention,
        CancellationToken ct
    )
    {
        var now = DateTimeOffset.UtcNow;

        return await context
            .Set<OutboxMessage>()
            .Where(m =>
                ( m.Status == OutboxStatus.Processed && m.ProcessedAt < now - processedRetention )
                || (
                    m.Status == OutboxStatus.Dead
                    && m.ProcessedAt != null
                    && m.ProcessedAt < now - deadRetention
                )
            )
            .ExecuteDeleteAsync(ct);
    }
}
