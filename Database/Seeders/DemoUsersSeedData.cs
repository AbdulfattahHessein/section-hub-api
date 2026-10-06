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

    private static readonly (
        string Name,
        string Email,
        string RoleName,
        UserType UserType,
        string? UniversityCode
    )[] Defaults =
    [
        (
            "د. أحمد الشريف",
            "lead@sectionhub.local",
            Role.Names.LeadInstructor,
            UserType.Professor,
            null
        ),
        (
            "د. نهلة فتحي",
            "lead2@sectionhub.local",
            Role.Names.LeadInstructor,
            UserType.Professor,
            null
        ),
        (
            "د. خالد إبراهيم",
            "lead3@sectionhub.local",
            Role.Names.LeadInstructor,
            UserType.Professor,
            null
        ),
        ("م. محمد علي", "ta@sectionhub.local", Role.Names.TA, UserType.TeachingAssistant, null),
        ("م. سارة حسن", "ta2@sectionhub.local", Role.Names.TA, UserType.TeachingAssistant, null),
        ("م. مصطفى كامل", "ta3@sectionhub.local", Role.Names.TA, UserType.TeachingAssistant, null),
        ("م. ريم عادل", "ta4@sectionhub.local", Role.Names.TA, UserType.TeachingAssistant, null),
        ("م. كريم عزت", "ta5@sectionhub.local", Role.Names.TA, UserType.TeachingAssistant, null),
        (
            "طالب تجريبي",
            "student@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260001"
        ),
        (
            "أحمد محمود",
            "student2@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260002"
        ),
        ("منى خالد", "student3@sectionhub.local", Role.Names.Student, UserType.Student, "20260003"),
        (
            "كريم سامي",
            "student4@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260004"
        ),
        ("هبة عادل", "student5@sectionhub.local", Role.Names.Student, UserType.Student, "20260005"),
        (
            "عمر فاروق",
            "student6@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260006"
        ),
        (
            "نورهان سيد",
            "student7@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260007"
        ),
        (
            "يوسف نبيل",
            "student8@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260008"
        ),
        (
            "مريم أحمد",
            "student9@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260009"
        ),
        (
            "عبدالله محمود",
            "student10@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260010"
        ),
        (
            "فاطمة الزهراء",
            "student11@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260011"
        ),
        ("حسن علي", "student12@sectionhub.local", Role.Names.Student, UserType.Student, "20260012"),
        (
            "زينب محمد",
            "student13@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260013"
        ),
        (
            "إبراهيم سعيد",
            "student14@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260014"
        ),
        (
            "سلمى طارق",
            "student15@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260015"
        ),
        (
            "محمود حسين",
            "student16@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260016"
        ),
        (
            "آية وليد",
            "student17@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260017"
        ),
        (
            "بلال رشدي",
            "student18@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260018"
        ),
        (
            "دينا سمير",
            "student19@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260019"
        ),
        (
            "شريف عادل",
            "student20@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260020"
        ),
        (
            "غادة فؤاد",
            "student21@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260021"
        ),
        (
            "هاني رمزي",
            "student22@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260022"
        ),
        (
            "إسراء كمال",
            "student23@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260023"
        ),
        (
            "طارق نور",
            "student24@sectionhub.local",
            Role.Names.Student,
            UserType.Student,
            "20260024"
        ),
    ];

    public static async Task SeedAsync(
        IAppDbContext context,
        IPasswordService passwords,
        CancellationToken cancellationToken = default
    )
    {
        var existingEmails = await context
            .Users.Select(x => x.Email)
            .ToListAsync(cancellationToken);

        var missing = Defaults.Where(x => !existingEmails.Contains(x.Email)).ToList();
        if (missing.Count == 0)
            return;

        var roles = await context
            .Roles.Where(x => missing.Select(m => m.RoleName).Distinct().Contains(x.Name))
            .ToDictionaryAsync(x => x.Name, x => x.Id, cancellationToken);

        foreach (var (name, email, roleName, userType, code) in missing)
        {
            var user = new User
            {
                Name = name,
                Email = email.ToLowerInvariant(),
                PasswordHash = string.Empty,
                UniversityCode = code,
                IsActive = true,
                UserType = userType,
            };
            user.PasswordHash = passwords.HashPassword(user, DefaultPassword);
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roles[roleName] });
            await context.Users.AddAsync(user, cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
