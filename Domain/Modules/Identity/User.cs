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

    /// <summary>
    /// When the account was deleted. A deleted account keeps every record it is attached to —
    /// attendance, grades, enrollments — because those are the section's history, not the
    /// person's; what it loses is its email and university code, so both can be used again.
    /// </summary>
    public DateTimeOffset? DeletedAtUtc { get; set; }

    /// <summary>Who deleted it, for the trail.</summary>
    public Guid? DeletedByUserId { get; set; }

    /// <summary>The address the account held before it was deleted, kept so a name can be traced.</summary>
    public string? OriginalEmail { get; set; }

    /// <summary>The university code the account held before it was deleted.</summary>
    public string? OriginalUniversityCode { get; set; }

    public ICollection<UserRole> UserRoles { get; set; } = [];
}

public partial class User
{
    /// <summary>
    /// The one place a role decides what kind of account it is.
    /// </summary>
    /// <remarks>
    /// Role and type are not two choices: a «طالب» account carrying the professor type lands in
    /// the staff area with no permissions and is refused by the student endpoints, and an admin
    /// typed as a student is a combination nobody documented. The server derives the type from
    /// the role so the two cannot disagree, and an explicit type that contradicts the role is
    /// refused rather than silently stored.
    /// </remarks>
    public static UserType TypeForRole(string roleName) =>
        roleName switch
        {
            Role.Names.Student => UserType.Student,
            Role.Names.TA => UserType.TeachingAssistant,
            Role.Names.LeadInstructor => UserType.Professor,
            // An administrator is staff: there is no separate admin surface for a type to name.
            Role.Names.Admin => UserType.Professor,
            _ => UserType.Student,
        };

    public static class Errors
    {
        public static Error TypeMustMatchRole(string roleName) =>
            new ValidationError(
                $"{nameof(User)}.{nameof(TypeMustMatchRole)}",
                $"نوع المستخدم لازم يطابق الدور «{roleName}»."
            );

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

        /// <summary>
        /// A deleted account cannot sign in. The answer is a 401, not a 404: the address is a real
        /// one the college deleted, and a 404 on the login route reads as "this endpoint does not
        /// exist". The sentence is what tells the person who to call.
        /// </summary>
        public static Error Deleted() =>
            new UnauthorizedError(
                $"{nameof(User)}.{nameof(Deleted)}",
                "الحساب ده اتحذف — كلّم إدارة الكلية لو محتاج ترجع لحسابك."
            );

        public static Error CannotDeleteSelf() =>
            new ValidationError("User.CannotDeleteSelf", "لا يمكنك حذف حسابك الحالي.");

        public static Error LastAdmin() =>
            new ValidationError("User.LastAdmin", "لا يمكن حذف آخر مدير نشط في النظام.");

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
