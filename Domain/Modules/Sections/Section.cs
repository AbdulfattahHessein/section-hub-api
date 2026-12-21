using Domain.Common;
using Domain.Modules.Academic;

namespace Domain.Modules.Sections;

public sealed partial class Section : Entity
{
    public Guid CourseOfferingId { get; set; }
    public required string SectionNumber { get; set; }
    public int MaxCapacity { get; set; }

    public CourseOffering CourseOffering { get; set; } = null!;
    public ICollection<SectionStaff> Staff { get; set; } = [];
    public ICollection<SectionScheduleSlot> ScheduleSlots { get; set; } = [];
    public ICollection<ActualSectionSession> Sessions { get; set; } = [];
    public ICollection<SectionEnrollment> Enrollments { get; set; } = [];
}

public sealed partial class Section
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(Section)}.{nameof(NotFound)}",
                $"تعذر العثور على السكشن ذي المعرف '{id}'."
            );

        public static Error DuplicateNumber(string number) =>
            new ValidationError(
                $"{nameof(Section)}.DuplicateNumber",
                $"يوجد سكشن مسجل بالفعل بالرقم '{number}' في هذا الطرح."
            );

        public static Error CapacityBelowEnrolled(int enrolled, int capacity) =>
            new ValidationError(
                $"{nameof(Section)}.CapacityBelowEnrolled",
                $"السعة الجديدة ({capacity}) أقل من عدد الطلاب المسكنين حالياً ({enrolled})."
            );
    }
}
