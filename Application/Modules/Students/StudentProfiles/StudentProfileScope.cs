using Application.Authentication;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Students.StudentProfiles;

public sealed record StudentInfo(
    Guid Id,
    string Name,
    string Email,
    string? UniversityCode,
    bool IsActive
);

public sealed record VisibleSection(
    Guid SectionId,
    Guid CourseOfferingId,
    string SectionNumber,
    string CourseCode,
    string CourseTitle
);

/// <summary>
/// Shared check: student exists + sections visible to the current user by scope
/// (admin sees all, lead sees their offerings, TA sees their sections).
/// </summary>
internal static class StudentProfileScope
{
    public static async Task<
        Result<(StudentInfo Student, List<VisibleSection> Sections)>
    > ResolveAsync(
        IAppDbContext context,
        IUserContext userContext,
        Guid studentId,
        Guid? termId,
        CancellationToken ct
    )
    {
        var student = await context
            .Users.Where(x => x.Id == studentId)
            .Select(x => new StudentInfo(x.Id, x.Name, x.Email, x.UniversityCode, x.IsActive))
            .SingleOrDefaultAsync(ct);

        if (student is null)
            return User.Errors.NotFound(studentId);

        var enrollments = await context
            .SectionEnrollments.Where(e => e.StudentId == studentId)
            .Where(e => !termId.HasValue || e.Section.CourseOffering.TermId == termId.Value)
            .Select(e => new VisibleSection(
                e.SectionId,
                e.Section.CourseOfferingId,
                e.Section.SectionNumber,
                e.Section.CourseOffering.Course.Code,
                e.Section.CourseOffering.Course.Title
            ))
            .ToListAsync(ct);

        var related = context.RelatedSectionIds(userContext);

        var visible = enrollments
            .Where(e => userContext.IsAdmin || (related != null && related.Contains(e.SectionId)))
            .ToList();

        // Fail closed. The old guard only fired when the student had enrollments, so a
        // caller who shares no section still got 200 - with the name, email and
        // university code - for any student with no enrollments, or whenever a termId
        // narrowed the enrollment list to nothing.
        if (!userContext.IsAdmin && visible.Count == 0)
            return User.Errors.Forbidden();

        return (student, visible);
    }
}
