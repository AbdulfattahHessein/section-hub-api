using Domain.Common;
using Domain.Modules.Academic;

namespace Domain.Modules.Sections;

public enum CalendarExceptionScope
{
    FullDay = 1,
    PartialDay = 2,
}

public sealed partial class AcademicCalendarException : Entity
{
    public Guid TermId { get; set; }
    public DateOnly Date { get; set; }
    public required string Reason { get; set; }
    public CalendarExceptionScope Scope { get; set; }

    public Term Term { get; set; } = null!;
}

public sealed partial class AcademicCalendarException
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(AcademicCalendarException)}.{nameof(NotFound)}",
                $"تعذر العثور على استثناء التقويم ذي المعرف '{id}'."
            );

        public static Error DuplicateDate() =>
            new ValidationError(
                $"{nameof(AcademicCalendarException)}.DuplicateDate",
                "يوجد استثناء مسجل بالفعل لهذا التاريخ في هذا الفصل الدراسي."
            );
    }
}
