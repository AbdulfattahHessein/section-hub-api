using Domain.Common;

namespace Domain.Modules.Academic;

public sealed partial class Course : Entity
{
    public required string Code { get; set; }
    public required string Title { get; set; }
    public required string Department { get; set; }
    public int AcademicLevel { get; set; }

    public ICollection<CourseOffering> Offerings { get; set; } = [];
}

public sealed partial class Course
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(Course)}.{nameof(NotFound)}",
                $"تعذر العثور على المقرر ذي المعرف '{id}'."
            );

        public static Error DuplicateCode(string code) =>
            new ValidationError(
                $"{nameof(Course)}.DuplicateCode",
                $"يوجد مقرر مسجل بالفعل بالكود '{code}'."
            );
    }
}
