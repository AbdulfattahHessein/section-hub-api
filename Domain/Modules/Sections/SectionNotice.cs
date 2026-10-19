using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;

namespace Domain.Modules.Sections;

public sealed partial class SectionNotice : Entity
{
    public Guid SectionId { get; set; }

    /// <summary>
    /// Optional curriculum week the notice refers to. A notice without a week is
    /// a general announcement for the whole section.
    /// </summary>
    public Guid? CurriculumWeekId { get; set; }

    public Guid TA_Id { get; set; }
    public required string Content { get; set; }

    public Section Section { get; set; } = null!;
    public CurriculumWeek? CurriculumWeek { get; set; }
    public User TA { get; set; } = null!;
}

public sealed partial class SectionNotice
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(SectionNotice)}.{nameof(NotFound)}",
                $"تعذر العثور على الإعلان ذي المعرف '{id}'."
            );

        public static Error WeekMismatch() =>
            new ValidationError(
                $"{nameof(SectionNotice)}.{nameof(WeekMismatch)}",
                "الأسبوع الأكاديمي لا ينتمي لنفس طرح مقرر السكشن."
            );

        public static Error MixedOfferings() =>
            new ValidationError(
                $"{nameof(SectionNotice)}.{nameof(MixedOfferings)}",
                "يجب أن تكون كل السكاشن المختارة تابعة لنفس طرح المقرر."
            );
    }
}
