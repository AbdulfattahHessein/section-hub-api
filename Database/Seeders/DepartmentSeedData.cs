using Application.Database;
using Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

internal static class DepartmentSeedData
{
    public static List<string> GetInitialDepartments() =>
        [
            "الإدارة العامة للابتكار",
            "إدارة تقنية المعلومات",
            "إدارة الموارد البشرية",
            "الإدارة المالية",
            "إدارة خدمة المتعاملين",
            "إدارة التخطيط الاستراتيجي",
            "إدارة الاتصال الحكومي",
            "إدارة الشؤون القانونية",
            "إدارة المشاريع",
            "إدارة الجودة والتميز المؤسسي",
        ];

    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        var existingNames = await context
            .Departments.Select(x => x.Name)
            .ToListAsync(cancellationToken);

        var missing = GetInitialDepartments()
            .Where(x => !existingNames.Contains(x))
            .Select(name => new Department { Name = name })
            .ToList();

        if (missing.Count == 0)
            return;

        await context.Departments.AddRangeAsync(missing, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }
}
