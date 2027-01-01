using Application.Authentication;
using Application.Database;

namespace Application.Database.Extensions;

/// <summary>
/// Row-level scoping by data relationship instead of role names.
/// - Admin: unrestricted (null = no filter).
/// - Everyone else: only rows related to the caller (staff of the section,
///   enrolled in it, or lead of its offering). Unknown/new roles are
///   denied by default (fail-closed).
/// </summary>
public static class DataScopeExtensions
{
    public static IQueryable<Guid>? RelatedSectionIds(this IAppDbContext context, IUserContext user)
    {
        if (user.IsAdmin)
            return null;

        var staff = context
            .SectionStaff.Where(s => s.TA_UserId == user.UserId)
            .Select(s => s.SectionId);

        var enrolled = context
            .SectionEnrollments.Where(e => e.StudentId == user.UserId)
            .Select(e => e.SectionId);

        var led = context
            .Sections.Where(s => s.CourseOffering.LeadInstructorId == user.UserId)
            .Select(s => s.Id);

        return staff.Concat(enrolled).Concat(led).Distinct();
    }

    /// <summary>
    /// Offerings the caller reaches: leads them, staffs one of their sections, or is enrolled in
    /// one of them. Null = unrestricted (admin).
    /// </summary>
    public static IQueryable<Guid>? RelatedOfferingIds(this IAppDbContext context, IUserContext user)
    {
        if (user.IsAdmin)
            return null;

        var me = user.UserId;

        var led = context.CourseOfferings.Where(o => o.LeadInstructorId == me).Select(o => o.Id);

        var staffed = context
            .SectionStaff.Where(s => s.TA_UserId == me)
            .Select(s => s.Section.CourseOfferingId);

        var enrolled = context
            .SectionEnrollments.Where(e => e.StudentId == me)
            .Select(e => e.Section.CourseOfferingId);

        return led.Concat(staffed).Concat(enrolled).Distinct();
    }

    /// <summary>
    /// Offerings the caller teaches or leads: their own lead rows plus the offerings of the
    /// sections they staff. Enrolled-only offerings are deliberately absent — being a student of
    /// a course is not a teaching relationship. Null = unrestricted (admin).
    /// </summary>
    public static IQueryable<Guid>? TeachingOfferingIds(
        this IAppDbContext context,
        IUserContext user
    )
    {
        if (user.IsAdmin)
            return null;

        var me = user.UserId;

        var led = context.CourseOfferings.Where(o => o.LeadInstructorId == me).Select(o => o.Id);

        var staffed = context
            .SectionStaff.Where(s => s.TA_UserId == me)
            .Select(s => s.Section.CourseOfferingId);

        return led.Concat(staffed).Distinct();
    }

    /// <summary>
    /// Sections the caller teaches or leads (no enrolled-only rows).
    /// Null = unrestricted (admin).
    /// </summary>
    public static IQueryable<Guid>? TeachingSectionIds(
        this IAppDbContext context,
        IUserContext user
    )
    {
        if (user.IsAdmin)
            return null;

        var staff = context
            .SectionStaff.Where(s => s.TA_UserId == user.UserId)
            .Select(s => s.SectionId);

        var led = context
            .Sections.Where(s => s.CourseOffering.LeadInstructorId == user.UserId)
            .Select(s => s.Id);

        return staff.Concat(led).Distinct();
    }
}
