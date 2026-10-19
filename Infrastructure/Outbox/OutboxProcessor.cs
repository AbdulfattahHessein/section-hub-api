using Application.Common.Outbox;
using Application.Database;
using Database.Outbox;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Outbox;

/// <summary>
/// Pumps outbox messages: every payload is a serialized MediatR INotification
/// (EventType stores its assembly-qualified name) and is dispatched exactly
/// like an in-process publish. At-least-once semantics — a message is marked
/// Processed only after its handler succeeds; repeated failures park it Dead.
/// </summary>
/// <remarks>
/// A message is one unit of work, so its failure leaves nothing behind: whatever its handler
/// staged before throwing is rolled back rather than committed into the batch — otherwise the
/// retry would write a second copy of it, and its pushes would announce rows that were dropped.
/// <para>
/// The pump assumes it is the only one running. A second instance would pick up the same Pending
/// rows and deliver them twice; running more than one would need a claim (a lease column, or
/// <c>WITH (UPDLOCK, READPAST)</c> on the poll), which is a deliberate schema decision, not an
/// accident — so it is written down here instead.
/// </para>
/// </remarks>
public sealed class OutboxProcessor(
    IAppDbContext context,
    IPublisher publisher,
    IEnumerable<IOutboxAfterCommit> afterCommit,
    ILogger<OutboxProcessor> logger
)
{
    public const int BatchSize = 20;
    private const int MaxRetries = 5;

    public async Task<int> ProcessPendingAsync(CancellationToken ct = default)
    {
        var hooks = afterCommit.ToArray();

        var messages = await context
            .Set<OutboxMessage>()
            .Where(m => m.Status == OutboxStatus.Pending && m.RetryCount < MaxRetries)
            .OrderBy(m => m.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        foreach (var message in messages)
        {
            // What was already staged before this message ran. Anything staged from here on
            // belongs to this message alone, so a failure can hand back exactly its own work.
            var stagedRows = StagedRows();
            var checkpoints = hooks.Select(hook => (Hook: hook, At: hook.Checkpoint())).ToArray();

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
                // A handler that threw may have staged part of its work on the way down. Left in
                // the tracker it would ride into the commit below, so the retry would write it
                // again — and its pushes would announce rows that were never kept.
                foreach (var (hook, at) in checkpoints)
                    hook.Rollback(at);

                DiscardRowsStagedSince(stagedRows);

                message.RetryCount++;
                message.LastError = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;

                if (message.RetryCount >= MaxRetries)
                    message.Status = OutboxStatus.Dead;

                logger.LogWarning(ex, "Outbox message {MessageId} failed", message.Id);
            }
        }

        // One commit for the whole batch (per-message saves were a choke point).
        await context.SaveChangesAsync(ct);

        // Only now can the batch be announced. A push sent from inside a handler would have
        // escaped before this commit, so a failed commit would leave the recipient with a
        // notification that does not exist — and hand them a second one on the retry. On a
        // throw above, nothing is flushed and the staged pushes die with the scope.
        foreach (var hook in hooks)
            await hook.FlushAsync(ct);

        return messages.Count(m => m.Status == OutboxStatus.Processed);
    }

    /// <summary>Everything the scope is currently tracking, compared by reference.</summary>
    private HashSet<object> StagedRows() =>
        context
            .ChangeTracker.Entries()
            .Select(entry => entry.Entity)
            .ToHashSet(ReferenceEqualityComparer.Instance);

    private void DiscardRowsStagedSince(HashSet<object> staged)
    {
        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (entry.State == EntityState.Added && !staged.Contains(entry.Entity))
                entry.State = EntityState.Detached;
        }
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
                (m.Status == OutboxStatus.Processed && m.ProcessedAt < now - processedRetention)
                || (m.Status == OutboxStatus.Dead && m.CreatedAt < now - deadRetention)
            )
            .ExecuteDeleteAsync(ct);

        return deleted;
    }
}
