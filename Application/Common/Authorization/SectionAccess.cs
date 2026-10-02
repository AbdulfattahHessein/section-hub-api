using Application.Authentication;
using Application.Database;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Common.Authorization;

internal static class SectionAccess
{
    public static bool IsAdmin(IUserContext user) => user.Roles.Contains(Role.Names.Admin);

    public static async Task<bool> CanAccessSectionAsync(
        IAppDbContext context,
        IUserContext user,
        Guid sectionId,
        CancellationToken ct
    )
    {
        if (IsAdmin(user))
            return true;

        var section = await context
            .Sections.Include(x => x.Staff)
            .Include(x => x.CourseOffering)
            .SingleOrDefaultAsync(x => x.Id == sectionId, ct);

        if (section is null)
            return false;

        if (user.Roles.Contains(Role.Names.LeadInstructor))
            return section.CourseOffering.LeadInstructorId == user.UserId;

        if (user.Roles.Contains(Role.Names.TA))
            return section.Staff.Any(x => x.TA_UserId == user.UserId);

        return false;
    }

    public static async Task<ActualSectionSession?> GetAccessibleSessionAsync(
        IAppDbContext context,
        IUserContext user,
        Guid sessionId,
        CancellationToken ct
    )
    {
        var session = await context
            .ActualSectionSessions.Include(x => x.Section)
            .ThenInclude(x => x.Staff)
            .Include(x => x.Section)
            .ThenInclude(x => x.CourseOffering)
            .SingleOrDefaultAsync(x => x.Id == sessionId, ct);

        if (session is null)
            return null;

        if (IsAdmin(user))
            return session;

        if (session.EffectiveTA_Id == user.UserId)
            return session;

        if (
            user.Roles.Contains(Role.Names.LeadInstructor)
            && session.Section.CourseOffering.LeadInstructorId == user.UserId
        )
            return session;

        if (
            user.Roles.Contains(Role.Names.TA)
            && session.Section.Staff.Any(x => x.TA_UserId == user.UserId)
        )
            return session;

        return null;
    }
}
