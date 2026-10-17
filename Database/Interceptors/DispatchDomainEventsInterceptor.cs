using System.Runtime.CompilerServices;
using Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Database.Interceptors;

internal class DispatchDomainEventsInterceptor(IServiceScopeFactory scopeFactory)
    : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        eventData.Context?.SnapshotDomainEvents();
        return ValueTask.FromResult(result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not null)
            await DispatchAndClearAsync(eventData.Context, cancellationToken);

        return result;
    }

    private async Task DispatchAndClearAsync(DbContext context, CancellationToken ct)
    {
        var domainEvents = context.GetSnapshotDomainEvents();
        context.ClearSnapshotDomainEvents();

        if (domainEvents.Count == 0)
            return;

        // Create a fresh scope so scoped services (e.g. INotificationService) resolve correctly
        await using var scope = scopeFactory.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        foreach (var notification in domainEvents)
        {
            await mediator.Publish(notification, ct);
        }
    }
}

internal static class DbContextDomainEventExtensions
{
    private static readonly ConditionalWeakTable<DbContext, List<IDomainEvent>> _snapshots = [];

    public static void SnapshotDomainEvents(this DbContext context)
    {
        var events = context
            .ChangeTracker.Entries<IHasDomainEvents>()
            .Where(e => e.Entity.DomainEvents.Count != 0)
            .SelectMany(e => e.Entity.DomainEvents)
            .ToList();

        _snapshots.AddOrUpdate(context, events);

        // Clear from entities now — they're safely captured
        foreach (var entry in context.ChangeTracker.Entries<IHasDomainEvents>())
            entry.Entity.ClearDomainEvents();
    }

    public static List<IDomainEvent> GetSnapshotDomainEvents(this DbContext context) =>
        _snapshots.TryGetValue(context, out var events) ? events : [];

    public static void ClearSnapshotDomainEvents(this DbContext context) =>
        _snapshots.Remove(context);
}
