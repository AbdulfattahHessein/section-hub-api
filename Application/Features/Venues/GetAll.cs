using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.Venues;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(string? SearchTerm, VenueType? VenueType, int? MinCapacity)
        : IResultRequest<List<Response>>;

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
            LabDetails = v.LabDetails == null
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

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Venues.ApplyFilters(query)
            .OrderBy(x => x.Name)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<Venue> ApplyFilters(this IQueryable<Venue> query, GetAll.Query q)
    {
        if (q.SearchTerm is not null)
            query = query.SearchBy(q.SearchTerm, x => x.Name, x => x.Building!);
        if (q.VenueType.HasValue)
            query = query.Where(x => x.VenueType == q.VenueType.Value);
        if (q.MinCapacity.HasValue)
            query = query.Where(x => x.Capacity >= q.MinCapacity.Value);
        return query;
    }
}
