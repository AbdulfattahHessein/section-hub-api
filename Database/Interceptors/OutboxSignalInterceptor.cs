using System.Runtime.CompilerServices;
using Application.Common.Outbox;
using Database.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Database.Interceptors;

/// <summary>
/// Wakes the outbox pump the moment a queued message is committed, so delivery is not left to
/// the next poll.
/// </summary>
/// <remarks>
/// The pulse has to follow the commit, not precede it: a pump woken before the row is visible
/// would find nothing, go back to sleep, and the row would then wait out a full poll interval
/// anyway. That is why the decision is taken on the way in and the pulse is sent on the way out.
/// </remarks>
internal sealed class OutboxSignalInterceptor(IOutboxSignal signal) : SaveChangesInterceptor
{
    /// <summary>
    /// The contexts whose current save queued a message. Keyed weakly, so a request's context
    /// is not kept alive by its own wake-up, and per context, so a concurrent save cannot see
    /// someone else's flag.
    /// </summary>
    private static readonly ConditionalWeakTable<DbContext, object> Queued = [];

    private static readonly object Flag = new();

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not { } context)
            return base.SavingChangesAsync(eventData, result, cancellationToken);

        // Clear first: a save that throws never reaches the pulse, and a stale flag would
        // otherwise make some later, unrelated save wake the pump for nothing.
        Queued.Remove(context);

        if (
            context
                .ChangeTracker.Entries<OutboxMessage>()
                .Any(entry => entry.State == EntityState.Added)
        )
            Queued.AddOrUpdate(context, Flag);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is { } context && Queued.Remove(context))
            signal.Pulse();

        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }
}
