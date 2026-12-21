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

    /// <summary>When the sheet was signed off. Null while the session is still open.</summary>
    public DateTimeOffset? AttendanceClosedAt { get; set; }

    /// <summary>Who signed it off.</summary>
    public Guid? AttendanceClosedBy_Id { get; set; }

    /// <summary>
    /// Why the sheet was reopened after a sign-off. Reopening is an exception, so the reason
    /// travels with the session and the audit trail keeps every change around it.
    /// </summary>
    public string? AttendanceEditReason { get; set; }

    /// <summary>
    /// The session this meeting compensates, when this one is a makeup. Null for a regular
    /// session, so the timetable can still read "a session happened" without joining anything.
    /// </summary>
    public Guid? MakeupForSessionId { get; set; }

    public Section Section { get; set; } = null!;
    public Venue Venue { get; set; } = null!;
    public User OriginalTA { get; set; } = null!;
    public User EffectiveTA { get; set; } = null!;
    public User? AttendanceClosedBy { get; set; }
    public ActualSectionSession? MakeupFor { get; set; }
    public ICollection<ActualSectionSession> Makeups { get; set; } = [];
}

public sealed partial class ActualSectionSession
{
    /// <summary>
    /// Whether attendance can still be marked. A cancelled session never took place, so its
    /// roster is history: marking it would count a meeting the section did not have.
    /// </summary>
    public bool AcceptsAttendance => Status != SessionStatus.Cancelled;

    /// <summary>
    /// A signed-off sheet is frozen until someone reopens it with a reason: the point of a
    /// sign-off is that the numbers stop moving while grades are computed from them.
    /// </summary>
    public bool IsAttendanceClosed => AttendanceClosedAt is not null;

    /// <summary>
    /// A makeup compensates a meeting that did not happen, so a compensation cannot itself be
    /// compensated: the graph stays one level deep and the timetable never chains surrogates.
    /// </summary>
    public bool CanBeCompensated => MakeupForSessionId is null;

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

        public static Error AttendanceClosed() =>
            new ValidationError(
                $"{nameof(ActualSectionSession)}.AttendanceClosed",
                "الجلسة معتمدة — افتحها للتعديل قبل أي تغيير في الحضور."
            );

        public static Error NothingToApprove() =>
            new ValidationError(
                $"{nameof(ActualSectionSession)}.{nameof(NothingToApprove)}",
                "لا يوجد حضور مسجّل في هذه الجلسة — سجّل الحضور ثم اعتمدها."
            );

        public static Error UnmarkedStudents(int count) =>
            new ValidationError(
                $"{nameof(ActualSectionSession)}.{nameof(UnmarkedStudents)}",
                $"يوجد {count} طالباً بدون حالة حضور — حدد الجميع قبل الاعتماد."
            );

        public static Error ReopenReasonRequired() =>
            new ValidationError(
                $"{nameof(ActualSectionSession)}.{nameof(ReopenReasonRequired)}",
                "سبب إعادة فتح الجلسة إجباري."
            );

        public static Error MakeupTargetNotFound(Guid id) =>
            new ValidationError(
                $"{nameof(ActualSectionSession)}.{nameof(MakeupTargetNotFound)}",
                $"الجلسة المطلوب تعويضها غير موجودة في هذا السكشن ('{id}')."
            );

        public static Error MakeupOfMakeup() =>
            new ValidationError(
                $"{nameof(ActualSectionSession)}.{nameof(MakeupOfMakeup)}",
                "لا يمكن ربط تعويض بجلسة تعويض — اربطه بالجلسة الأصلية."
            );

        public static Error AlreadyCompensated() =>
            new ValidationError(
                $"{nameof(ActualSectionSession)}.{nameof(AlreadyCompensated)}",
                "هذه الجلسة لها جلسة تعويض بالفعل."
            );
    }
}
