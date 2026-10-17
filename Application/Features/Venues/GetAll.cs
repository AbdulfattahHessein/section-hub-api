using System.Linq.Expressions;
using Application.Common.CQRS;
using Application.Common.Pagination;
using Application.Database;
using Domain.Common;
using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Venues;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, PagedList<GetAll.Response>>
{
    public sealed record Query(string? SearchTerm, VenueType? VenueType, int? MinCapacity)
        : PagedRequest<Response>,
            IVenueFilter;

    public sealed record LabDetailsDto(
        int? ComputersCount,
        bool HasProjector,
        bool HasInternet,
        string? Notes
    );

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required string Name { get; init; }
        public required VenueType VenueType { get; init; }
        public string? Building { get; init; }
        public string? Floor { get; init; }
        public required int Capacity { get; init; }
        public LabDetailsDto? LabDetails { get; init; }
    };

    public static Expression<Func<Venue, Response>> Selector =>
        v => new Response
        {
            Id = v.Id,
            Name = v.Name,
            VenueType = v.VenueType,
            Building = v.Building,
            Floor = v.Floor,
            Capacity = v.Capacity,
            // Empty lab-details (all defaults) carry no info: normalize to null for display.
            LabDetails =
                v.LabDetails == null
                || (
                    v.LabDetails.ComputersCount == null
                    && !v.LabDetails.HasProjector
                    && !v.LabDetails.HasInternet
                    && v.LabDetails.Notes == null
                )
                    ? null
                    : new LabDetailsDto(
                        v.LabDetails.ComputersCount,
                        v.LabDetails.HasProjector,
                        v.LabDetails.HasInternet,
                        v.LabDetails.Notes
                    ),
        };

    public async Task<Result<PagedList<Response>>> Handle(
        Query query,
        CancellationToken ct = default
    ) =>
        await context
            .Venues.ApplyFilters(query)
            .OrderBy(x => x.Name)
            .Select(Selector)
            .ToPagedListAsync(query.Page, query.PageSize, ct);
}
