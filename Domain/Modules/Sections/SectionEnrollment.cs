using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;

namespace Domain.Modules.Sections;

public sealed partial class SectionEnrollment
{
    public Guid SectionId { get; set; }
    public Guid StudentId { get; set; }

    public Section Section { get; set; } = null!;
    public User Student { get; set; } = null!;
}

public sealed partial class SectionEnrollment
{
    public static class Errors
    {
        public static Error AlreadyEnrolled() =>
            new ValidationError(
                $"{nameof(SectionEnrollment)}.AlreadyEnrolled",
                "هذا الطالب مسكن بالفعل في هذا السكشن."
            );

        public static Error AlreadyEnrolledInOffering() =>
            new ValidationError(
                $"{nameof(SectionEnrollment)}.AlreadyEnrolledInOffering",
                "هذا الطالب مسكن بالفعل في سكشن آخر لنفس الطرح."
            );

        public static Error InvalidStudent() =>
            new ValidationError(
                $"{nameof(SectionEnrollment)}.InvalidStudent",
                "يجب أن يكون المستخدم طالبا نشطا."
            );

        public static Error SectionFull() =>
            new ValidationError(
                $"{nameof(SectionEnrollment)}.SectionFull",
                "وصل السكشن للسعة القصوى."
            );
    }
}
