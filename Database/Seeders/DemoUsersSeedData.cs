using Application.Authentication;
using Application.Database;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

/// <summary>
/// Demo accounts for local testing (login with these credentials).
/// Idempotent: existing emails are skipped.
/// </summary>
internal static class DemoUsersSeedData
{
    public const string DefaultPassword = "Test@123456";

    private static readonly (string Name, string Email, string RoleName, string? UniversityCode)[] Defaults =
    [
        ("د. أحمد الشريف", "lead@sectionhub.local", Role.Names.LeadInstructor, null),
        ("م. محمد علي", "ta@sectionhub.local", Role.Names.TA, null),
        ("م. سارة حسن", "ta2@sectionhub.local", Role.Names.TA, null),
        ("طالب تجريبي", "student@sectionhub.local", Role.Names.Student, "20260001"),
        ("أحمد محمود", "student2@sectionhub.local", Role.Names.Student, "20260002"),
        ("منى خالد", "student3@sectionhub.local", Role.Names.Student, "20260003"),
        ("كريم سامي", "student4@sectionhub.local", Role.Names.Student, "20260004"),
        ("هبة عادل", "student5@sectionhub.local", Role.Names.Student, "20260005"),
        ("عمر فاروق", "student6@sectionhub.local", Role.Names.Student, "20260006"),
        ("نورهان سيد", "student7@sectionhub.local", Role.Names.Student, "20260007"),
        ("يوسف نبيل", "student8@sectionhub.local", Role.Names.Student, "20260008"),
    ];

    public static async Task SeedAsync(
        IAppDbContext context,
        IPasswordService passwords,
        CancellationToken cancellationToken = default
    )
    {
        var existingEmails = await context.Users.Select(x => x.Email).ToListAsync(cancellationToken);

        var missing = Defaults.Where(x => !existingEmails.Contains(x.Email)).ToList();
        if (missing.Count == 0)
            return;

        var roles = await context.Roles
            .Where(x => missing.Select(m => m.RoleName).Distinct().Contains(x.Name))
            .ToDictionaryAsync(x => x.Name, x => x.Id, cancellationToken);

        foreach (var (name, email, roleName, code) in missing)
        {
            var user = new User
            {
                Name = name,
                Email = email.ToLowerInvariant(),
                PasswordHash = string.Empty,
                UniversityCode = code,
                IsActive = true,
            };
            user.PasswordHash = passwords.HashPassword(user, DefaultPassword);
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roles[roleName] });
            await context.Users.AddAsync(user, cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
