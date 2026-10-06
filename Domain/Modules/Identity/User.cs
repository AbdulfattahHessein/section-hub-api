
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

        public static Error UniversityCodeExists(string code) =>
            new ValidationError(
                $"{nameof(User)}.UniversityCodeExists",
                $"الكود الجامعي '{code}' مسجل بالفعل."
            );

        public static Error Inactive() =>
            new UnauthorizedError($"{nameof(User)}.Inactive", "الحساب غير نشط.");

        public static Error InvalidCredentials() =>
            new UnauthorizedError(
                $"{nameof(User)}.InvalidCredentials",
                "بيانات الدخول غير صحيحة."
            );

        public static Error Forbidden() =>
            new UnauthorizedError($"{nameof(User)}.Forbidden", "غير مصرح لك بتنفيذ هذا الإجراء.");
    }
}
