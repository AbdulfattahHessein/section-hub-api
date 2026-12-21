using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Identity;
using Domain.Modules.Sections;

namespace Domain.Modules.Grading;

public sealed partial class StudentBonusRecord : Entity
{
    public Guid StudentId { get; set; }
    public Guid CourseOfferingId { get; set; }
    public Guid? ActualSectionSessionId { get; set; }
    public decimal Points { get; set; }
    public required string Reason { get; set; }
    public Guid AwardedBy_TA_Id { get; set; }

    public User Student { get; set; } = null!;
    public CourseOffering CourseOffering { get; set; } = null!;
    public ActualSectionSession? Session { get; set; }
    public User AwardedBy { get; set; } = null!;
}

public sealed partial class StudentBonusRecord
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(StudentBonusRecord)}.{nameof(NotFound)}",
                $"تعذر العثور على سجل البونص ذي المعرف '{id}'."
            );

        public static Error StudentNotEnrolled() =>
            new ValidationError(
                $"{nameof(StudentBonusRecord)}.StudentNotEnrolled",
                "الطالب غير مسكن في أي سكشن تابع لهذا المقرر."
            );
    }
}
