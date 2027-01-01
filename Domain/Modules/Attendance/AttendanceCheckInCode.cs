using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;

namespace Domain.Modules.Attendance;

/// <summary>
/// A short-lived code a TA projects as a QR. A student who scans it and confirms marks their
/// own attendance for that session, in the same sheet the TA already keeps.
/// </summary>
/// <remarks>
/// One live code per session: opening a new one retires the previous in the same save, so a
/// screenshot of an old code stops working the moment the TA rotates it. Rows are kept after
/// they expire — they say when the sheet was opened and by whom, which the manual path cannot.
/// </remarks>
public sealed partial class AttendanceCheckInCode : Entity
{
    public Guid ActualSectionSessionId { get; set; }

    /// <summary>
    /// The secret the rotating code is derived from. It never leaves the server and never
    /// appears in the QR — the code the phone scans is a short HMAC of it.
    /// </summary>
    public required string Token { get; set; }

    /// <summary>
    /// The part of the scanned address that finds this window. Stable for the window's life,
    /// short enough to type, and useless without the rotating code beside it.
    /// </summary>
    public required string PublicId { get; set; }
    public DateTimeOffset OpensAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public Guid IssuedBy_Id { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>
    /// When the TA stopped the rotation, if they did. A paused code keeps the value it had at
    /// that instant, so the QR on the projector stops changing under a student's phone.
    /// </summary>
    public DateTimeOffset? PausedAt { get; set; }

    public ActualSectionSession Session { get; set; } = null!;
    public User IssuedBy { get; set; } = null!;
}

public sealed partial class AttendanceCheckInCode
{
    /// <summary>
    /// How long one code stays live. Long enough to cover a roll call, short enough that a
    /// code forwarded after the session is worthless. Rotating issues a fresh one.
    /// </summary>
    public const int DefaultWindowMinutes = 20;

    /// <summary>
    /// How long one rotating code lives. A screenshot forwarded after half a minute is already
    /// stale, which is the point: the QR on the TA's screen is the only live one.
    /// </summary>
    public const int StepSeconds = 30;

    public bool IsRevoked => RevokedAt is not null;

    public bool IsLive(DateTimeOffset now) =>
        RevokedAt is null && now >= OpensAt && now < ExpiresAt;

    public static class Errors
    {
        public static Error NotFound() =>
            new NotFoundError(
                $"{nameof(AttendanceCheckInCode)}.{nameof(NotFound)}",
                "هذا الكود غير صحيح أو لم يعد موجوداً."
            );

        public static Error Expired() =>
            new ValidationError(
                $"{nameof(AttendanceCheckInCode)}.{nameof(Expired)}",
                "انتهت مدة الكود — اطلب من المعيد تحديثه."
            );

        public static Error Revoked() =>
            new ValidationError(
                $"{nameof(AttendanceCheckInCode)}.{nameof(Revoked)}",
                "أُغلق تسجيل الحضور لهذه الجلسة."
            );

        public static Error NotEnrolled() =>
            new ForbiddenError(
                $"{nameof(AttendanceCheckInCode)}.{nameof(NotEnrolled)}",
                "أنت غير مسجّل في هذا السكشن."
            );

        public static Error AlreadyMarked() =>
            new ValidationError(
                $"{nameof(AttendanceCheckInCode)}.{nameof(AlreadyMarked)}",
                "سجلك في هذه الجلسة محدد بالفعل — راجع معيد السكشن لو فيه خطأ."
            );

        /// <summary>
        /// A scan that arrives before the session's own start. The window has an end, not a
        /// beginning, so without this the code a TA opens early would fill a sheet for a class
        /// that has not met — and a session dated next week would collect «حاضر» today.
        /// </summary>
        public static Error NotStarted() =>
            new ValidationError(
                $"{nameof(AttendanceCheckInCode)}.{nameof(NotStarted)}",
                "الجلسة لسه ما بدأتش — استنى ميعاد بداية الجلسة وحاول تاني."
            );
    }
}
