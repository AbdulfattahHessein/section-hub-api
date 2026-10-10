using Domain.Common;

namespace Domain.Modules.Identity;

public sealed partial class Role : Entity
{
    public required string Name { get; set; }
    public string? Description { get; set; }

    public ICollection<UserRole> UserRoles { get; set; } = [];
    public ICollection<RolePermission> RolePermissions { get; set; } = [];
}

public sealed partial class Role
{
    public static class Names
    {
        public const string Admin = "Admin";
        public const string LeadInstructor = "عضو هيئة تدريس";
        public const string TA = "عضو هيئة معاونة";
        public const string Student = "طالب";
    }

    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(Role)}.{nameof(NotFound)}",
                $"تعذر العثور على الدور ذي المعرف '{id}'."
            );

        public static Error NotFoundByName(string name) =>
            new NotFoundError(
                $"{nameof(Role)}.{nameof(NotFoundByName)}",
                $"تعذر العثور على الدور '{name}'."
            );

        public static Error DuplicateName(string name) =>
            new ValidationError(
                $"{nameof(Role)}.DuplicateName",
                $"يوجد دور مسجل بالفعل بالاسم '{name}'."
            );
    }
}
