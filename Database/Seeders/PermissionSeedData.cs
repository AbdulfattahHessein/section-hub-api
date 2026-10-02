using Application.Database;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

internal static class PermissionSeedData
{
    private static readonly (string Name, string DisplayName, string Resource, string Action)[] Defaults =
    [
        ("users.manage", "إدارة المستخدمين", "Users", "Manage"),
        ("roles.manage", "إدارة الأدوار والصلاحيات", "Roles", "Manage"),
        ("venues.manage", "إدارة المعامل والقاعات", "Venues", "Manage"),
        ("curriculum.manage", "إدارة أسابيع المنهج", "Curriculum", "Manage"),
        ("curriculum.view", "عرض الماتريال والمحتوى", "Curriculum", "View"),
        ("sections.assign", "تعيين المعيدين والطلاب للسكاشن", "Sections", "Assign"),
        ("attendance.mark", "رصد الحضور والغياب", "Attendance", "Mark"),
        ("grades.enter", "رصد الدرجات", "Grades", "Enter"),
        ("grades.view", "عرض الدرجات", "Grades", "View"),
        ("bonus.grant", "منح درجات البونص", "Bonus", "Grant"),
        ("notices.publish", "نشر إعلانات السكشن", "Notices", "Publish"),
    ];

    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await context.Permissions.Select(x => x.Name).ToListAsync(cancellationToken);

        var missing = Defaults
            .Where(x => !existing.Contains(x.Name))
            .Select(x => new Permission
            {
                Name = x.Name,
                DisplayName = x.DisplayName,
                Resource = x.Resource,
                Action = x.Action,
            })
            .ToList();

        if (missing.Count == 0)
            return;

        await context.Permissions.AddRangeAsync(missing, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }
}
