using Domain.Common;
using Domain.Modules.Identity;

namespace Domain.Modules.Sections;

public sealed partial class SectionStaff
{
    public Guid SectionId { get; set; }
    public Guid TA_UserId { get; set; }
    public bool IsPrimary { get; set; }

    public Section Section { get; set; } = null!;
    public User TA { get; set; } = null!;
}

public sealed partial class SectionStaff
{
    public static class Errors
    {
        public static Error AlreadyAssigned() =>
            new ValidationError(
                $"{nameof(SectionStaff)}.AlreadyAssigned",
                "هذا المعيد مسند بالفعل لهذا السكشن."
            );

        public static Error InvalidTA() =>
            new ValidationError(
                $"{nameof(SectionStaff)}.InvalidTA",
                "يجب أن يكون المستخدم نشطا بدور معيد."
            );

        public static Error PrimaryRequired() =>
            new ValidationError(
                $"{nameof(SectionStaff)}.PrimaryRequired",
                "يجب أن يكون للسكشن معيد أساسي واحد."
            );
    }
}
