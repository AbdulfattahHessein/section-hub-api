using Domain.Common;

namespace Domain.Modules.Academic;

/// <summary>
/// One week of a term. Weeks are generated from the term's own start and end,
/// so a row exists only where a type other than the default is set.
/// </summary>
public sealed partial class TermWeek : Entity
{
    public Guid TermId { get; set; }
    public int WeekNumber { get; set; }
    public TermWeekType Type { get; set; } = TermWeekType.Teaching;
    public DateTimeOffset StartDate { get; set; }
    public DateTimeOffset EndDate { get; set; }

    public Term Term { get; set; } = null!;
}

public sealed partial class TermWeek
{
    public static class Errors
    {
        public static Error NotFound(Guid termId, int weekNumber) =>
            new NotFoundError(
                $"{nameof(TermWeek)}.{nameof(NotFound)}",
                $"تعذر العثور على الأسبوع رقم '{weekNumber}' في الفصل الدراسي ذي المعرف '{termId}'."
            );
    }
}
