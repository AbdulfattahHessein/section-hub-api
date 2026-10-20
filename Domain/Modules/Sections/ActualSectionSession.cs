using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Venues;

namespace Domain.Modules.Sections;

/// <summary>
/// Lifecycle of a scheduled meeting. Values are persisted as integers —
/// 4 is intentionally skipped: it belonged to <c>CancelledDueToHoliday</c>,
/// removed together with academic calendar exceptions.
/// </summary>
public enum SessionStatus
{
    Scheduled = 1,
    Rescheduled = 2,
    Cancelled = 3,
    Makeup = 5,
    Completed = 6,
}

public sealed partial class ActualSectionSession : Entity
{
    public Guid SectionId { get; set; }
    public int WeekNumber { get; set; }
    public Guid VenueId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public Guid OriginalTA_Id { get; set; }
    public Guid EffectiveTA_Id { get; set; }
    public SessionStatus Status { get; set; }
    public string? ChangeReason { get; set; }

    public Section Section { get; set; } = null!;
    public Venue Venue { get; set; } = null!;
    public User OriginalTA { get; set; } = null!;
    public User EffectiveTA { get; set; } = null!;
}

public sealed partial class ActualSectionSession
{
    /// <summary>
    /// Whether attendance can still be marked. A cancelled session never took place, so its
    /// roster is history: marking it would count a meeting the section did not have.
    /// </summary>
    public bool AcceptsAttendance => Status != SessionStatus.Cancelled;

    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(ActualSectionSession)}.{nameof(NotFound)}",
                $"تعذر العثور على جلسة السكشن ذات المعرف '{id}'."
            );

        public static Error DuplicateWeekSession(int week) =>
            new ValidationError(
                $"{nameof(ActualSectionSession)}.DuplicateWeekSession",
                $"يوجد جلسة مسجلة بالفعل لهذا السكشن في الأسبوع '{week}'."
            );

        public static Error ChangeReasonRequired() =>
            new ValidationError(
                $"{nameof(ActualSectionSession)}.ChangeReasonRequired",
                "سبب التغيير إجباري عند تعديل أو إلغاء الجلسة."
            );

        public static Error AttendanceOnCancelled() =>
            new ValidationError(
                $"{nameof(ActualSectionSession)}.AttendanceOnCancelled",
                "لا يمكن تسجيل الحضور في جلسة ملغية — الجلسة لم تنعقد."
            );
    }
}
