using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;

namespace Domain.Modules.Grading;

public sealed partial class StudentGradeRecord : Entity
{
    public Guid AssessmentItemId { get; set; }
    public Guid StudentId { get; set; }
    public Guid? ActualSectionSessionId { get; set; }
    public decimal Score { get; set; }
    public string? Notes { get; set; }
    public Guid RecordedBy_TA_Id { get; set; }

    public AssessmentItem AssessmentItem { get; set; } = null!;
    public User Student { get; set; } = null!;
    public ActualSectionSession? Session { get; set; }
    public User RecordedBy { get; set; } = null!;
}

public sealed partial class StudentGradeRecord
{
    public static class Errors
    {
        public static Error ScoreOutOfRange(decimal max) =>
            new ValidationError(
                $"{nameof(StudentGradeRecord)}.ScoreOutOfRange",
                $"الدرجة يجب أن تكون بين 0 و '{max}'."
            );

        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(StudentGradeRecord)}.{nameof(NotFound)}",
                $"تعذر العثور على سجل الدرجة ذي المعرف '{id}'."
            );

        public static Error NothingToRevert() =>
            new ValidationError(
                $"{nameof(StudentGradeRecord)}.{nameof(NothingToRevert)}",
                "مفيش درجة قديمة أرجع لها — التعديل ده أول تسجيل للدرجة."
            );

        public static Error StudentNotEnrolled() =>
            new ValidationError(
                $"{nameof(StudentGradeRecord)}.StudentNotEnrolled",
                "الطالب غير مسكن في أي سكشن تابع لهذا المقرر."
            );
    }
}
