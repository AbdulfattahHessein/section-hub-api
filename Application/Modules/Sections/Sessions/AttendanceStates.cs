using Domain.Modules.Sections;

namespace Application.Modules.Sections.Sessions;

/// <summary>
/// The one place the delivery state of a session is decided: a cancelled meeting is cancelled,
/// a signed-off sheet is held whatever its date, a date that has passed without a sign-off is
/// pending, and the rest is upcoming or rescheduled. <see cref="SessionStatus"/> records the
/// schedule and never moves, so it cannot answer this on its own.
/// </summary>
public static class AttendanceStates
{
    public const string Cancelled = "cancelled";
    public const string Held = "held";
    public const string Pending = "pending";
    public const string Rescheduled = "rescheduled";
    public const string Upcoming = "upcoming";

    public static string Of(
        SessionStatus status,
        DateOnly date,
        DateTimeOffset? attendanceClosedAt,
        DateOnly today
    )
    {
        if (status == SessionStatus.Cancelled)
            return Cancelled;
        if (attendanceClosedAt is not null)
            return Held;
        if (date < today)
            return Pending;
        if (status == SessionStatus.Rescheduled)
            return Rescheduled;
        return Upcoming;
    }
}
