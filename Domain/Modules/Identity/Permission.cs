using Domain.Common;

namespace Domain.Modules.Identity;

public sealed partial class Permission : Entity
{
    public required string Name { get; set; }
    public required string DisplayName { get; set; }
    public required string Resource { get; set; }
    public required string Action { get; set; }

    public ICollection<RolePermission> RolePermissions { get; set; } = [];
}

public sealed partial class Permission
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(Permission)}.{nameof(NotFound)}",
                $"تعذر العثور على الصلاحية ذات المعرف '{id}'."
            );

        public static Error NotFoundByName(string name) =>
            new NotFoundError(
                $"{nameof(Permission)}.{nameof(NotFoundByName)}",
                $"تعذر العثور على الصلاحية '{name}'."
            );
    }
}
