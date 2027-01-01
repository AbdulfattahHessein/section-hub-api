namespace Application.Common.Attendance;

/// <summary>
/// The absence thresholds, in one record so a deployment can tune them from
/// configuration without a rebuild. The defaults are the SRS proposal
/// (15% warning, 25% denial) and the staff screening line.
/// </summary>
public sealed record AttendanceSettings
{
    /// <summary>Absence rate, in percent, that earns the first warning.</summary>
    public int WarningAbsencePercent { get; init; } = 15;

    /// <summary>Absence rate, in percent, that earns the denial warning.</summary>
    public int DenialAbsencePercent { get; init; } = 25;

    /// <summary>Attendance rate below which the staff dashboard lists a student as at risk.</summary>
    public int RiskAttendancePercent { get; init; } = 75;

    /// <summary>How long a QR check-in window stays open, in minutes.</summary>
    public int CheckInWindowMinutes { get; init; } = 20;

    /// <summary>How long one QR code stays current, in seconds.</summary>
    public int CheckInRotateSeconds { get; init; } = 30;

    /// <summary>
    /// How long after a session's start a scan still counts as on time, in minutes. Past it the
    /// row is written as "late" instead of "present".
    /// </summary>
    public int CheckInLateGraceMinutes { get; init; } = 15;

    /// <summary>
    /// Whether absence notices are also sent by email. The in-system row is the record; this
    /// switch stops the copies for the whole installation without touching anyone's own toggle.
    /// </summary>
    public bool EmailNotificationsEnabled { get; init; } = true;
}
