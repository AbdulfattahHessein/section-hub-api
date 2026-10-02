using Domain.Common;

namespace Domain.Users;

public sealed partial class Department : Entity
{
    public required string Name { get; set; }
}

public sealed partial class Department
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(Department)}.{nameof(NotFound)}",
                $"تعذر العثور على القسم ذي المعرف '{id}'."
            );
    }
}
