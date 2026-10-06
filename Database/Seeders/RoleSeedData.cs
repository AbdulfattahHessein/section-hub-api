using Application.Database;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

internal static class RoleSeedData
{
    private static readonly (string Name, string Description)[] Defaults =
    [
        (Role.Names.Admin, "مدير النظام / المنسق"),
        (Role.Names.LeadInstructor, "أستاذ المقرر"),
        (Role.Names.TA, "المعيد"),
        (Role.Names.Student, "الطالب"),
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
            })
            .ToList();

        if (missing.Count != 0)
        {
            await context.Roles.AddRangeAsync(missing, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
