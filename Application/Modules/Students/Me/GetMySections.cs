using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Students.Me;

/// <summary>
/// The sections this student is enrolled in, as a list.
/// </summary>
/// <remarks>
/// The student's own surface: no staff fields, no staff ids, and no filter a caller can widen.
/// The scope is the caller's id, so the endpoint has nothing to leak even when it is called by an
/// account that also holds staff permissions — the point of <c>/api/me</c> is that the answer is
/// about the caller, not about what the caller may do.
/// </remarks>
public sealed class GetMySections(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetMySections.Query, List<GetMySections.Response>>
{
    public sealed record Query : IResultRequest<List<Response>>;

    public sealed record Response(
        Guid SectionId,
        Guid CourseOfferingId,
        string SectionNumber,
        string CourseCode,
        string CourseTitle,
        string? TaName
    );

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;

        // Plain columns only in the projection. A correlated "first staff member's name" inside
        // it is the shape that answered 500 on a real student call, so the name is resolved in a
        // second read and joined in memory — the same shape the absence page already uses.
        var sections = await context
            .SectionEnrollments.AsNoTracking()
            .Where(e => e.StudentId == me)
            .Select(e => new
            {
                e.SectionId,
                e.Section.CourseOfferingId,
                e.Section.SectionNumber,
                Code = e.Section.CourseOffering.Course.Code,
                Title = e.Section.CourseOffering.Course.Title,
            })
            .ToListAsync(ct);

        if (sections.Count == 0)
            return new List<Response>();

        var sectionIds = sections.Select(s => s.SectionId).ToList();

        // The primary TA is the one the page names; a section with several staff falls back to
        // the first, so the row never shows an empty teacher.
        var staff = await context
            .SectionStaff.AsNoTracking()
            .Where(st => sectionIds.Contains(st.SectionId))
            .Select(st => new
            {
                st.SectionId,
                st.IsPrimary,
                Name = st.TA.Name,
            })
            .ToListAsync(ct);

        var taBySection = staff
            .GroupBy(x => x.SectionId)
            .ToDictionary(
                g => g.Key,
                g => (g.FirstOrDefault(x => x.IsPrimary) ?? g.First()).Name
            );

        return sections
            .Select(s => new Response(
                s.SectionId,
                s.CourseOfferingId,
                s.SectionNumber,
                s.Code,
                s.Title,
                taBySection.GetValueOrDefault(s.SectionId)
            ))
            .OrderBy(r => r.CourseCode, StringComparer.Ordinal)
            .ThenBy(r => r.SectionNumber, StringComparer.Ordinal)
            .ToList();
    }
}
