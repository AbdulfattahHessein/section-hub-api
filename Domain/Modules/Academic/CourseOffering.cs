using Domain.Common;
using Domain.Modules.Identity;

namespace Domain.Modules.Academic;

public sealed partial class CourseOffering : Entity
{
    public Guid CourseId { get; set; }
    public Guid TermId { get; set; }
    public Guid LeadInstructorId { get; set; }
    public decimal YearWorkMaxScore { get; set; }

    public Course Course { get; set; } = null!;
    public Term Term { get; set; } = null!;
    public User LeadInstructor { get; set; } = null!;
}

public sealed partial class CourseOffering
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(CourseOffering)}.{nameof(NotFound)}",
                $"تعذر العثور على طرح المقرر ذي المعرف '{id}'."
            );

        public static Error DuplicateOffering() =>
            new ValidationError(
                $"{nameof(CourseOffering)}.DuplicateOffering",
                "هذا المقرر مطروح بالفعل في هذا الفصل الدراسي."
            );

        public static Error InvalidLeadInstructor() =>
            new ValidationError(
                $"{nameof(CourseOffering)}.InvalidLeadInstructor",
                "أستاذ المقرر يجب أن يكون مستخدما نشطا بدور أستاذ مقرر."
            );
    }
}
