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

/// <summary>
/// How a row got on the sheet. The TA's own marking and a student's QR confirmation are not
/// the same evidence, and a disputed absence is settled by which one wrote the row.
/// </summary>
public enum AttendanceSource
{
    Manual = 1,
    Qr = 2,
}

public sealed partial class AttendanceRecord : Entity
{
    public Guid ActualSectionSessionId { get; set; }
    public Guid StudentId { get; set; }
    public AttendanceStatus Status { get; set; }
    public bool IsGuest { get; set; }
    public Guid? HomeSectionId { get; set; }
    public string? ExcusedReason { get; set; }

    /// <summary>Who wrote the row: the TA from the sheet, or the student from their phone.</summary>
    public AttendanceSource Source { get; set; } = AttendanceSource.Manual;

    /// <summary>
    /// When the student confirmed their own attendance. Null on rows a TA wrote, and cleared
    /// if a TA later overrides a QR row — the row then says what actually stands.
    /// </summary>
    public DateTimeOffset? CheckedInAt { get; set; }

    /// <summary>
    /// The address the phone confirmed from. Evidence, not a rule: several students on one
    /// address is how a shared code looks, and the TA decides what it means.
    /// </summary>
    public string? CheckInIp { get; set; }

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

        /// <summary>
        /// A batch arrived for a student who is no longer on this section's roster: the sheet
        /// the caller edited is out of date, and saving it would attach a mark to nobody.
        /// </summary>
        public static Error StaleRoster() =>
            new ValidationError(
                $"{nameof(AttendanceRecord)}.{nameof(StaleRoster)}",
                "قائمة الطلاب تغيّرت — أعد تحميل الصفحة ثم احفظ مرة أخرى."
            );
    }
}
