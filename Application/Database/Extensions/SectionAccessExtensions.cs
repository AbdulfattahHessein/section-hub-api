using Application.Authentication;
using Application.Database;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Database.Extensions;

/// <summary>
/// Relationship-based access as composable filters (no role names).
/// Constraints are applied at the database level: single roundtrip,
/// no entity materialization for checks, minimal includes for reads.
/// </summary>
public static class SectionAccessExtensions
{
    public static IQueryable<Section> WhereAccessible(
        this IQueryable<Section> query,
        IUserContext user
    )
    {
        if (user.IsAdmin)
            return query;

        var me = user.UserId;
        return query.Where(s =>
            s.CourseOffering.LeadInstructorId == me || s.Staff.Any(st => st.TA_UserId == me)
        );
    }

    public static IQueryable<ActualSectionSession> WhereAccessible(
        this IQueryable<ActualSectionSession> query,
        IUserContext user
    )
    {
        if (user.IsAdmin)
            return query;

        var me = user.UserId;
        return query.Where(s =>
            s.EffectiveTA_Id == me
            || s.Section.CourseOffering.LeadInstructorId == me
            || s.Section.Staff.Any(st => st.TA_UserId == me)
        );
    }

    /// <summary>Single EXISTS query — nothing is materialized.</summary>
    public static Task<bool> CanAccessSectionAsync(
        this IQueryable<Section> sections,
        IUserContext user,
        Guid sectionId,
        CancellationToken ct = default
    ) => sections.AsNoTracking().WhereAccessible(user).AnyAsync(s => s.Id == sectionId, ct);

    /// <summary>
    /// Single filtered query with only the navigation callers need
    /// (Section → CourseOffering). No Staff materialization.
    /// </summary>
    public static Task<ActualSectionSession?> AccessibleSessionAsync(
        this IQueryable<ActualSectionSession> sessions,
        IUserContext user,
        Guid sessionId,
        CancellationToken ct = default
    ) =>
        sessions
            .AsNoTracking()
            .WhereAccessible(user)
            .Include(s => s.Section)
                .ThenInclude(s => s.CourseOffering)
            .SingleOrDefaultAsync(s => s.Id == sessionId, ct);

    /// <summary>
    /// Teaching access to one section in a single EXISTS query (staff of the section, or the
    /// lead of its offering). The write-side counterpart of <see cref="WhereAccessible"/>:
    /// a permission says what a user may do, this says on which rows.
    /// </summary>
    public static Task<bool> CanTeachSectionAsync(
        this IQueryable<Section> sections,
        IAppDbContext context,
        IUserContext user,
        Guid sectionId,
        CancellationToken ct = default
    )
    {
        if (user.IsAdmin)
            return Task.FromResult(true);

        var teaching = context.TeachingSectionIds(user)!;

        return teaching.Where(id => id == sectionId).AnyAsync(ct);
    }

    /// <summary>
    /// Teaching access to an offering in a single EXISTS query
    /// (replaces sections-list + lead/staff roundtrips).
    /// </summary>
    public static Task<bool> CanAccessOfferingAsync(
        this IQueryable<Section> sections,
        IAppDbContext context,
        IUserContext user,
        Guid offeringId,
        CancellationToken ct = default
    )
    {
        if (user.IsAdmin)
            return Task.FromResult(true);

        var offeringSections = sections
            .Where(s => s.CourseOfferingId == offeringId)
            .Select(s => s.Id);
        var teaching = context.TeachingSectionIds(user)!;
        return teaching.Where(id => offeringSections.Contains(id)).AnyAsync(ct);
    }
}
