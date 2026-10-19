using Application.Authentication;
using Application.Database;
using Domain.Modules.Identity;

namespace Application.Modules.Identity.Users;

/// <summary>
/// Creating a student account is Identity's job. A module that needs one — enrolment import
/// minting accounts for a class list, for instance — hands the work over instead of writing
/// to the Users table itself.
/// </summary>
/// <remarks>
/// Nothing is persisted here: the caller keeps its own <c>SaveChangesAsync</c> and its
/// all-or-nothing transaction.
/// </remarks>
public static class StudentAccounts
{
    /// <summary>
    /// Builds and tracks a student account. The initial password is the generated email;
    /// the student changes it after the first login.
    /// </summary>
    public static User Create(
        IAppDbContext context,
        IPasswordService passwords,
        Role studentRole,
        string name,
        string universityCode,
        string email
    )
    {
        var user = new User
        {
            Name = name,
            Email = email,
            PasswordHash = string.Empty,
            UniversityCode = universityCode,
            IsActive = true,
            UserType = UserType.Student,
        };

        user.PasswordHash = passwords.HashPassword(user, email);
        user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = studentRole.Id });
        context.Users.Add(user);

        return user;
    }
}
