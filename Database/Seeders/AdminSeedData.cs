using Application.Authentication;
using Application.Database;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

internal static class AdminSeedData
{
    public const string DefaultEmail = "admin@sectionhub.local";
    public const string DefaultPassword = "Admin@123456";
    public const string DefaultName = "System Admin";

    public static async Task SeedAsync(
        IAppDbContext context,
        IPasswordService passwords,
        string email,
        string password,
        CancellationToken cancellationToken = default
    )
    {
        if (await context.Users.AnyAsync(cancellationToken))
            return;

        var adminRole = await context.Roles.SingleAsync(
            x => x.Name == Role.Names.Admin,
            cancellationToken
        );

        var admin = new User
        {
            Name = DefaultName,
            Email = email.ToLowerInvariant(),
            PasswordHash = string.Empty,
            IsActive = true,
            // Without this the seeded admin carried the enum's zero, which is not a user type at
            // all — the one account on the site whose type and role disagreed.
            UserType = User.TypeForRole(Role.Names.Admin),
        };
        admin.PasswordHash = passwords.HashPassword(admin, password);
        admin.UserRoles.Add(new UserRole { UserId = admin.Id, RoleId = adminRole.Id });

        await context.Users.AddAsync(admin, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }
}
