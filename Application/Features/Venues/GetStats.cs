using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Venues;

public sealed class GetStats(IAppDbContext context)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record Response(
        int Total = 0,
        int LabsCount = 0,
        int LectureHallsCount = 0,
        int ClassroomsCount = 0
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var total = await context.Venues.CountAsync(ct);

        if (total == 0)
            return new Response();

        var typeCountsDic = await context
            .Venues.GroupBy(x => x.VenueType)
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
