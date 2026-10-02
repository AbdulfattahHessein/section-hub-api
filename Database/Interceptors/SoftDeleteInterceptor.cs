using Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Database.Interceptors;

internal sealed class SoftDeleteInterceptor : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is null)
        {
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        IEnumerable<EntityEntry<ISoftDeletable>> entries = eventData
            .Context.ChangeTracker.Entries<ISoftDeletable>()
            .Where(e => e.State == EntityState.Deleted);

        foreach (var entry in entries)
        {
            entry.State = EntityState.Modified;

            entry.Entity.SoftDelete();

            var ownedEntries = eventData
                .Context.ChangeTracker.Entries()
                .Where(x => x.State == EntityState.Deleted && x.Metadata.IsOwned())
                .ToList();

            foreach (var ownedEntry in ownedEntries)
            {
                if (ownedEntry.Metadata.IsInOwnershipPath(entry.Metadata))
                {
                    ownedEntry.State = EntityState.Modified;
                }
            }
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
