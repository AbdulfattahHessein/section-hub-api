using System.Linq.Expressions;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.AcademicYears;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(string? SearchTerm, bool? IsActive, bool? IsArchived)
        : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required string Name { get; init; }
        public required DateTimeOffset StartDate { get; init; }
        public required DateTimeOffset EndDate { get; init; }
        public required bool IsActive { get; init; }
        public required bool IsArchived { get; init; }
        public int TermsCount { get; init; }
    };

    public static Expression<Func<AcademicYear, Response>> Selector =>
        y => new Response
        {
            Id = y.Id,
            Name = y.Name,
            StartDate = y.StartDate,
            EndDate = y.EndDate,
            IsActive = y.IsActive,
            IsArchived = y.IsArchived,
            TermsCount = y.Terms.Count,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .AcademicYears.ApplyFilters(query)
            .OrderByDescending(x => x.StartDate)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<AcademicYear> ApplyFilters(
        this IQueryable<AcademicYear> query,
        GetAll.Query q
    )
    {
        if (q.SearchTerm is not null)
            query = query.SearchBy(q.SearchTerm, x => x.Name);
        if (q.IsActive.HasValue)
            query = query.Where(x => x.IsActive == q.IsActive.Value);
        if (q.IsArchived.HasValue)
            query = query.Where(x => x.IsArchived == q.IsArchived.Value);
        return query;
    }
}
