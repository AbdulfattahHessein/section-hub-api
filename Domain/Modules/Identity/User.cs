using Domain.Common;

namespace Domain.Modules.Identity;

public partial class User : Entity
{
    public required string Name { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public string? UniversityCode { get; set; }
    public bool IsActive { get; set; } = true;
    public UserType UserType { get; set; }

    /// <summary>
    /// Bumped whenever the credentials change (password reset or change). Every token carries
    /// the value it was minted with, so a bump revokes all of that user's issued tokens at once
    /// without keeping a session table.
    /// </summary>
    public int TokenVersion { get; set; }

    /// <summary>Consecutive failed logins; reset on success or on a password reset.</summary>
    public int AccessFailedCount { get; set; }

    /// <summary>Until when the account refuses to log in after too many failures.</summary>
    public DateTimeOffset? LockoutEnd { get; set; }

    public ICollection<UserRole> UserRoles { get; set; } = [];
}

public partial class User
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(User)}.{nameof(NotFound)}",
                $"تعذر العثور على المستخدم ذي المعرف '{id}'."
            );

        public static Error EmailExists(string email) =>
            new ValidationError(
                $"{nameof(User)}.EmailExists",
                $"البريد الإلكتروني '{email}' مسجل بالفعل."
            );

        public static Error InvalidNotificationEmail() =>
            new ValidationError(
                $"{nameof(User)}.InvalidNotificationEmail",
                "بريد الإشعارات ليس بريداً صحيحاً."
            );

        public static Error UniversityCodeExists(string code) =>
            new ValidationError(
                $"{nameof(User)}.UniversityCodeExists",
                $"الكود الجامعي '{code}' مسجل بالفعل."
            );

        public static Error Inactive() =>
            new UnauthorizedError($"{nameof(User)}.Inactive", "الحساب غير نشط.");

        public static Error InvalidCredentials() =>
            new UnauthorizedError($"{nameof(User)}.InvalidCredentials", "بيانات الدخول غير صحيحة.");

        public static Error LockedOut(DateTimeOffset until) =>
            new UnauthorizedError(
                $"{nameof(User)}.LockedOut",
                $"الحساب مقفل مؤقتاً بسبب محاولات دخول فاشلة — أعد المحاولة بعد {until.ToLocalTime():HH:mm}."
            );

        public static Error Forbidden() =>
            new ForbiddenError($"{nameof(User)}.Forbidden", "غير مصرح لك بتنفيذ هذا الإجراء.");
    }
}
