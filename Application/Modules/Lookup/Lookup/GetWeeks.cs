using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Lookup.Lookup;

public sealed class GetWeeks(IAppDbContext context)
    : IResultRequestHandler<GetWeeks.Query, List<GetWeeks.Option>>
{
    public sealed record Query(Guid? CourseOfferingId) : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, Guid CourseOfferingId, int WeekNumber, string Title);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .CurriculumWeeks.ApplyFilters(query)
            .OrderBy(x => x.WeekNumber)
            .Select(x => new Option(x.Id, x.CourseOfferingId, x.WeekNumber, x.Title))
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<CurriculumWeek> ApplyFilters(
        this IQueryable<CurriculumWeek> q,
        GetWeeks.Query query
    )
    {
        if (query.CourseOfferingId.HasValue)
            q = q.Where(x => x.CourseOfferingId == query.CourseOfferingId.Value);
        return q;
    }
}
