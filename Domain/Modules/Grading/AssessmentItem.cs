using Domain.Common;
using Domain.Modules.Academic;

namespace Domain.Modules.Grading;

public enum AssessmentCategory
{
    Quiz = 1,
    LabTask = 2,
    Project = 3,
    Oral = 4,
}

public sealed partial class AssessmentItem : Entity
{
    public Guid CourseOfferingId { get; set; }
    public Guid? CurriculumWeekId { get; set; }
    public required string Title { get; set; }
    public AssessmentCategory Category { get; set; }
    public decimal MaxScore { get; set; }

    public CourseOffering CourseOffering { get; set; } = null!;
    public Curriculum.CurriculumWeek? CurriculumWeek { get; set; }
    public ICollection<StudentGradeRecord> GradeRecords { get; set; } = [];
}

public sealed partial class AssessmentItem
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(AssessmentItem)}.{nameof(NotFound)}",
                $"تعذر العثور على بند التقييم ذي المعرف '{id}'."
            );

        public static Error WeekMismatch() =>
            new ValidationError(
                $"{nameof(AssessmentItem)}.WeekMismatch",
                "الأسبوع الأكاديمي لا ينتمي لنفس طرح المقرر."
            );
    }
}
