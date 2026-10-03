using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Lookup;

/// <summary>
/// Lightweight scoped options for dropdowns. Auth-only (no resource permission
/// required) so TAs/students don't hit 403 on selects; row-level scoping applies.
/// </summary>
public sealed class GetOfferings(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetOfferings.Query, List<GetOfferings.Option>>
{
    public sealed record Query(Guid? TermId, Guid? AcademicYearId) : IResultRequest<List<Option>>;

    public sealed record Option(
        Guid Id,
        Guid CourseId,
        string CourseCode,
        string CourseTitle,
        Guid TermId,
        TermType TermType,
        string AcademicYearName
    );

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .CourseOfferings.ApplyFilters(query, context, userContext)
            .OrderBy(x => x.Course.Code)
            .Select(x => new Option(
                x.Id,
                x.CourseId,
                x.Course.Code,
                x.Course.Title,
                x.TermId,
                x.Term.TermType,
                x.Term.AcademicYear.Name
            ))
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<CourseOffering> ApplyFilters(
        this IQueryable<CourseOffering> q,
        GetOfferings.Query query,
        IAppDbContext context,
        IUserContext userContext
    )
    {
        if (query.TermId.HasValue)
            q = q.Where(x => x.TermId == query.TermId.Value);
        if (query.AcademicYearId.HasValue)
            q = q.Where(x => x.Term.AcademicYearId == query.AcademicYearId.Value);

        if (userContext.Roles.Contains(Role.Names.LeadInstructor)
            && !userContext.Roles.Contains(Role.Names.Admin))
            q = q.Where(x => x.LeadInstructorId == userContext.UserId);

        if (userContext.Roles.Contains(Role.Names.TA)
            && !userContext.Roles.Contains(Role.Names.Admin)
            && !userContext.Roles.Contains(Role.Names.LeadInstructor))
        {
            var myOfferings = context.Sections
                .Where(x => x.Staff.Any(s => s.TA_UserId == userContext.UserId))
                .Select(x => x.CourseOfferingId);
            q = q.Where(x => myOfferings.Contains(x.Id));
        }

        if (userContext.Roles.Contains(Role.Names.Student)
            && !userContext.Roles.Contains(Role.Names.Admin))
        {
            var myOfferings = context.SectionEnrollments
                .Where(x => x.StudentId == userContext.UserId)
                .Select(x => x.Section.CourseOfferingId);
            q = q.Where(x => myOfferings.Contains(x.Id));
        }

        return q;
    }
}
