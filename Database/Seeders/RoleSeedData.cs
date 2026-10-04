using Application.Database;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

internal static class RoleSeedData
{
    private static readonly (string Name, string Description, bool CanEnroll, bool CanTeach, bool CanLead)[] Defaults =
    [
        // Admin is pure administration (all permissions, no operational
        // capabilities): it must not appear in student/TA/instructor picklists.
        // A human who also teaches holds an extra teaching role instead.
        (Role.Names.Admin, "مدير النظام / المنسق", false, false, false),
        (Role.Names.LeadInstructor, "أستاذ المقرر", false, false, true),
        (Role.Names.TA, "المعيد", false, true, false),
        (Role.Names.Student, "الطالب", true, false, false),
    ];

    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await context.Roles.ToListAsync(cancellationToken);

        var missing = Defaults
            .Where(x => existing.All(r => r.Name != x.Name))
            .Select(x => new Role
            {
                Name = x.Name,
                Description = x.Description,
                CanEnroll = x.CanEnroll,
                CanTeach = x.CanTeach,
                CanLead = x.CanLead,
            })
            .ToList();

        if (missing.Count != 0)
        {
            await context.Roles.AddRangeAsync(missing, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        // Backfill لمرة واحدة: الصفوف القديمة (قبل عمود القدرات) كل أعلامها false.
        // أي تخصيص لاحق من الأدمن محفوظ ولا يُمس.
        var changed = false;
        foreach (var role in existing)
        {
            var def = Defaults.FirstOrDefault(x => x.Name == role.Name);
            if (def == default)
                continue;

            if (!role.CanEnroll && !role.CanTeach && !role.CanLead)
            {
                role.CanEnroll = def.CanEnroll;
                role.CanTeach = def.CanTeach;
                role.CanLead = def.CanLead;
                changed = true;
            }
        }

        if (changed)
            await context.SaveChangesAsync(cancellationToken);
    }
}
