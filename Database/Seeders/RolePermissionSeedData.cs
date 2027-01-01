using Application.Database;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;
using static Domain.Modules.Identity.Permissions;

namespace Database.Seeders;

internal static class RolePermissionSeedData
{
    private static readonly IReadOnlyList<string> LeadInstructor = new[]
    {
        AcademicYears.View,
        Terms.View,
        Courses.View,
        Offerings.View,
        Offerings.UpdateScore,
        Timetable.View,
        Venues.View,
        Sections.View,
        ScheduleSlots.View,
        Sessions.View,
        Enrollments.View,
        CurriculumWeeks.Create,
        CurriculumWeeks.View,
        CurriculumWeeks.Update,
        CurriculumWeeks.Delete,
        CurriculumResources.Create,
        CurriculumResources.View,
        CurriculumResources.ViewPrivate,
        CurriculumResources.Update,
        CurriculumResources.Delete,
        SectionNotices.Create,
        SectionNotices.View,
        SectionNotices.Update,
        SectionNotices.Delete,
        Attendance.View,
        AssessmentItems.Create,
        AssessmentItems.View,
        AssessmentItems.Update,
        AssessmentItems.Delete,
        GradeRecords.View,
        GradeRecords.Update,
        GradeAudit.View,
        Bonus.Create,
        Bonus.Delete,
        StudentProfiles.View,
        Notifications.View,
        Notifications.Update,
        Swaps.View,
    };

    private static readonly IReadOnlyList<string> TA = new[]
    {
        Timetable.View,
        Sections.View,
        ScheduleSlots.View,
        Sessions.View,
        Sessions.Create,
        Sessions.Update,
        Enrollments.View,
        Enrollments.Create,
        Enrollments.Delete,
        CurriculumWeeks.View,
        CurriculumResources.View,
        CurriculumResources.ViewPrivate,
        SectionNotices.Create,
        SectionNotices.View,
        SectionNotices.Update,
        SectionNotices.Delete,
        Attendance.Create,
        Attendance.View,
        AssessmentItems.View,
        GradeRecords.View,
        GradeRecords.Update,
        GradeAudit.View,
        Bonus.Create,
        Bonus.Delete,
        StudentProfiles.View,
        Notifications.View,
        Notifications.Update,
        Swaps.View,
        // A TA reviews the swap requests his students raise: the queue to see them and the
        // approve/decline pair to act on them. The permission check itself is unchanged.
        Swaps.ViewAll,
        Swaps.Review,
    };

    /// <summary>
    /// The student's own surface is <c>/api/me/*</c>, which is guarded by account type rather than
    /// by a permission (see <c>StudentOnly</c>), so a student holds no staff read permission at
    /// all: no <c>sessions:view</c>, <c>curriculum-weeks:view</c>, <c>section-notices:view</c> or
    /// <c>grade-records:view</c>. Holding those put staff endpoints within a student's reach and
    /// is what let a student page call one. What remains is what a student genuinely acts on:
    /// their notifications and their own swap requests.
    /// </summary>
    private static readonly IReadOnlyList<string> Student = new[]
    {
        ScheduleSlots.View,
        CurriculumResources.View,
        Notifications.View,
        Notifications.Update,
        Swaps.Create,
        Swaps.View,
        Swaps.Cancel,
    };

    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        var roles = await context.Roles.ToDictionaryAsync(x => x.Name, cancellationToken);
        var permissions = await context.Permissions.ToDictionaryAsync(
            x => x.Name,
            cancellationToken
        );

        var defaults = new Dictionary<string, IReadOnlyList<string>>
        {
            [Role.Names.Admin] = PermissionSeedData.CatalogNames(),
            [Role.Names.LeadInstructor] = LeadInstructor,
            [Role.Names.TA] = TA,
            [Role.Names.Student] = Student,
        };

        foreach (var (roleName, names) in defaults)
        {
            if (!roles.TryGetValue(roleName, out var role))
                continue;

            var existing = await context
                .RolePermissions.Where(x => x.RoleId == role.Id)
                .Select(x => x.PermissionId)
                .ToListAsync(cancellationToken);
            var existingSet = existing.ToHashSet();

            foreach (var name in names.Distinct())
            {
                if (!permissions.TryGetValue(name, out var permission))
                    continue;
                if (existingSet.Contains(permission.Id))
                    continue;

                await context.RolePermissions.AddAsync(
                    new RolePermission { RoleId = role.Id, PermissionId = permission.Id },
                    cancellationToken
                );
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
