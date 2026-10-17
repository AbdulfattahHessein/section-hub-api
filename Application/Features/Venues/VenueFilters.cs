using Application.Database;
using Application.Database.Extensions;
using Domain.Modules.Venues;

namespace Application.Features.Venues;

/// <summary>
/// Shared filters for the venue list (GetAll) and its counters (GetStats)
/// so the stat cards aggregate exactly the same filtered venue set.
/// </summary>
internal interface IVenueFilter
{
    string? SearchTerm { get; }
    VenueType? VenueType { get; }
    int? MinCapacity { get; }
}

internal static class VenueFilter
{
    public static IQueryable<Venue> ApplyFilters(this IQueryable<Venue> venues, IVenueFilter q)
    {
        if (!string.IsNullOrWhiteSpace(q.SearchTerm))
            venues = venues.SearchBy(q.SearchTerm, x => x.Name, x => x.Building!);

        if (q.VenueType.HasValue)
            venues = venues.Where(x => x.VenueType == q.VenueType.Value);

        if (q.MinCapacity.HasValue)
            venues = venues.Where(x => x.Capacity >= q.MinCapacity.Value);

        return venues;
    }
}
