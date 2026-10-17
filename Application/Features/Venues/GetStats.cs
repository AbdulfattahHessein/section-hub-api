using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Venues;

public sealed class GetStats(IAppDbContext context)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    /// <summary>Same filters as GetAll — counters follow the filters.</summary>
    public sealed record Query(string? SearchTerm, VenueType? VenueType, int? MinCapacity)
        : IVenueFilter,
            IResultRequest<Response>;

    public sealed record Response(
        int Total = 0,
        int LabsCount = 0,
        int LectureHallsCount = 0,
        int ClassroomsCount = 0
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var venues = context.Venues.ApplyFilters(query);

        var total = await venues.CountAsync(ct);

        if (total == 0)
            return new Response();

        var typeCountsDic = await venues
            .GroupBy(x => x.VenueType)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Type, x => x.Count, ct);

        return new Response(
            total,
            typeCountsDic.GetValueOrDefault(VenueType.Lab),
            typeCountsDic.GetValueOrDefault(VenueType.LectureHall),
            typeCountsDic.GetValueOrDefault(VenueType.Classroom)
        );
    }
}
