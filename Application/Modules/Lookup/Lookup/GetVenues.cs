using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Lookup.Lookup;

public sealed class GetVenues(IAppDbContext context)
    : IResultRequestHandler<GetVenues.Query, List<GetVenues.Option>>
{
    public sealed record Query : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, string Name, VenueType VenueType, int Capacity);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Venues.OrderBy(x => x.Name)
            .Select(x => new Option(x.Id, x.Name, x.VenueType, x.Capacity))
            .ToListAsync(ct);
}
