using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Lookup;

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

        if (userContext.Roles.Contains(Role.Names.TA)
            && !userContext.Roles.Contains(Role.Names.Admin)
            && !userContext.Roles.Contains(Role.Names.LeadInstructor))
            q = q.Where(x => x.Staff.Any(s => s.TA_UserId == userContext.UserId));

        if (userContext.Roles.Contains(Role.Names.Student)
            && !userContext.Roles.Contains(Role.Names.Admin))
            q = q.Where(x => x.Staff.Any() && context.SectionEnrollments.Any(e =>
                e.SectionId == x.Id && e.StudentId == userContext.UserId));

        return q;
    }
}
