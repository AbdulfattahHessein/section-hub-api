using Domain.Common;
using Domain.Modules.Academic;

namespace Domain.Modules.Curriculum;

public sealed partial class CurriculumWeek : Entity
{
    public Guid CourseOfferingId { get; set; }
    public int WeekNumber { get; set; }
    public required string Title { get; set; }
    public string? Objectives { get; set; }
    public bool IsPublished { get; set; }

    public CourseOffering CourseOffering { get; set; } = null!;
    public ICollection<CurriculumResource> Resources { get; set; } = [];
}

public sealed partial class CurriculumWeek
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(CurriculumWeek)}.{nameof(NotFound)}",
                $"تعذر العثور على الأسبوع الأكاديمي ذي المعرف '{id}'."
            );

        public static Error DuplicateWeekNumber(int week) =>
            new ValidationError(
                $"{nameof(CurriculumWeek)}.DuplicateWeekNumber",
                $"يوجد أسبوع مسجل بالفعل بالرقم '{week}' في هذا الطرح."
            );
    }
}
