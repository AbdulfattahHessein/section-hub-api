using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;

namespace Domain.Modules.Attendance;

public enum AttendanceStatus
{
    Present = 1,
    Absent = 2,
    Late = 3,
    Excused = 4,
}

public sealed partial class AttendanceRecord : Entity
{
    public Guid ActualSectionSessionId { get; set; }
    public Guid StudentId { get; set; }
    public AttendanceStatus Status { get; set; }
    public bool IsGuest { get; set; }
    public Guid? HomeSectionId { get; set; }
    public string? ExcusedReason { get; set; }

    public ActualSectionSession Session { get; set; } = null!;
    public User Student { get; set; } = null!;
    public Section? HomeSection { get; set; }
}

public sealed partial class AttendanceRecord
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(AttendanceRecord)}.{nameof(NotFound)}",
                $"تعذر العثور على سجل الحضور ذي المعرف '{id}'."
            );

        public static Error DuplicateWeekAttendance() =>
            new ValidationError(
                $"{nameof(AttendanceRecord)}.DuplicateWeekAttendance",
                "هذا الطالب مسجل حضوره بالفعل في هذا الأسبوع لنفس المقرر."
            );

        public static Error NoHomeSection() =>
            new ValidationError(
                $"{nameof(AttendanceRecord)}.NoHomeSection",
                "الطالب الضيف يجب أن يكون مسكنا في سكشن آخر لنفس الطرح."
            );
    }
}
