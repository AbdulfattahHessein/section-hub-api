using Domain.Common;

namespace Domain.Modules.Academic;

public enum TermType
{
    Fall = 1,
    Spring = 2,
    Summer = 3,
}

public sealed partial class Term : Entity
{
    public Guid AcademicYearId { get; set; }
    public TermType TermType { get; set; }
    public DateTimeOffset StartDate { get; set; }
    public DateTimeOffset EndDate { get; set; }
    public bool IsCurrent { get; set; }

    public AcademicYear AcademicYear { get; set; } = null!;
    public ICollection<CourseOffering> Offerings { get; set; } = [];
}

public sealed partial class Term
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(Term)}.{nameof(NotFound)}",
                $"تعذر العثور على الفصل الدراسي ذي المعرف '{id}'."
            );

        public static Error DuplicateType(Guid yearId, TermType type) =>
            new ValidationError(
                $"{nameof(Term)}.DuplicateType",
                $"يوجد فصل دراسي من النوع '{type}' مسجل بالفعل في هذه السنة الأكاديمية."
            );
    }
}
