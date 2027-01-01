using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Lookup.Lookup;

public sealed class GetWeeks(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetWeeks.Query, List<GetWeeks.Option>>
{
    public sealed record Query(Guid? CourseOfferingId) : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, Guid CourseOfferingId, int WeekNumber, string Title);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default)
    {
        var weeks = context.CurriculumWeeks.ApplyFilters(query);

        // A dropdown is still a read: the same offering scope and the same publication rule the
        // curriculum list applies, or a student reads next week's title through the picker.
        var scope = context.RelatedOfferingIds(userContext);
        if (scope is not null)
            weeks = weeks.Where(x => scope.Contains(x.CourseOfferingId));

        var teaching = context.TeachingOfferingIds(userContext);
        if (teaching is not null)
            weeks = weeks.Where(x => x.IsPublished || teaching.Contains(x.CourseOfferingId));

        return await weeks
            .OrderBy(x => x.WeekNumber)
            .Select(x => new Option(x.Id, x.CourseOfferingId, x.WeekNumber, x.Title))
            .ToListAsync(ct);
    }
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
