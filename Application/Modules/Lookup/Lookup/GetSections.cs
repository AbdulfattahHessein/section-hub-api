using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Lookup.Lookup;

public sealed class GetSections(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetSections.Query, List<GetSections.Option>>
{
    public sealed record Query(Guid? CourseOfferingId) : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, Guid CourseOfferingId, string SectionNumber);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Sections.ApplyFilters(query, context, userContext)
            .OrderBy(x => x.SectionNumber)
            .Select(x => new Option(x.Id, x.CourseOfferingId, x.SectionNumber))
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<Section> ApplyFilters(
        this IQueryable<Section> q,
        GetSections.Query query,
        IAppDbContext context,
        IUserContext userContext
    )
    {
        if (query.CourseOfferingId.HasValue)
            q = q.Where(x => x.CourseOfferingId == query.CourseOfferingId.Value);

        // Relation-based scope: sections I belong to — no role names.
        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null)
            q = q.Where(x => scope.Contains(x.Id));

        return q;
    }
}
