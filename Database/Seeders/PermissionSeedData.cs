using System.Reflection;
using Application.Database;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

internal static class PermissionSeedData
{
    private static readonly Dictionary<string, string> ResourceAr = new()
    {
        ["users"] = "المستخدمين",
        ["roles"] = "الأدوار",
        ["permissions"] = "الصلاحيات",
        ["notifications"] = "الإشعارات",
        ["academic-years"] = "السنوات الأكاديمية",
        ["terms"] = "الفصول الدراسية",
        ["courses"] = "المقررات",
        ["offerings"] = "طرح المقررات",
        ["venues"] = "الأماكن",
        ["sections"] = "السكاشن",
        ["timetable"] = "الجدول",
        ["schedule-slots"] = "المواعيد المخططة",
        ["sessions"] = "الجلسات",
        ["curriculum-weeks"] = "أسابيع المنهج",
        ["curriculum-resources"] = "موارد المنهج",
        ["section-notices"] = "إعلانات السكاشن",
        ["enrollments"] = "التسكين",
        ["attendance"] = "الحضور",
        ["assessment-items"] = "بنود التقييم",
        ["grade-records"] = "الدرجات",
        ["bonus"] = "البونص",
        ["student-profiles"] = "ملفات الطلاب",
        ["swaps"] = "تبديل السكاشن",
    };

    private static readonly Dictionary<string, string> ActionAr = new()
    {
        ["create"] = "إنشاء",
        ["view"] = "عرض",
        ["view-private"] = "عرض الخاص",
        ["update"] = "تعديل",
        ["update-score"] = "تعديل درجة",
        ["delete"] = "حذف",
        ["cancel"] = "إلغاء",
        ["review"] = "مراجعة",
        ["view-all"] = "عرض الكل",
        ["settings"] = "إعدادات",
    };

    public static IReadOnlyList<string> CatalogNames() =>
        typeof(Permissions)
            .GetNestedTypes()
            .SelectMany(t =>
                t.GetFields(
                    BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy
                )
            )
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
            .Select(f => (string)f.GetValue(null)!)
            .ToList();

    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await context.Permissions.Select(x => x.Name).ToListAsync(cancellationToken);
        var existingSet = existing.ToHashSet();

        foreach (var name in CatalogNames())
        {
            if (existingSet.Contains(name))
                continue;

            var parts = name.Split(':');
            var resource = parts[0];
            var action = parts[1];

            await context.Permissions.AddAsync(
                new Permission
                {
                    Name = name,
                    DisplayName =
                        $"{ActionAr.GetValueOrDefault(action, action)} {ResourceAr.GetValueOrDefault(resource, resource)}",
                    Resource = resource,
                    Action = action,
                },
                cancellationToken
            );
        }

        await context.SaveChangesAsync(cancellationToken);

        // Remove stale permissions no longer part of the current catalog.
        var catalog = CatalogNames().ToHashSet();
        var stale = await context
            .Permissions.Where(x => !catalog.Contains(x.Name))
            .ToListAsync(cancellationToken);

        if (stale.Count != 0)
        {
            context.Permissions.RemoveRange(stale);
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
