using Domain.Common;

namespace Domain.Modules.Attendance;

/// <summary>
/// The absence thresholds, stored so an administrator can tune them at runtime
/// from the UI. One row: the values are policy-wide, not per section.
/// </summary>
public sealed partial class AttendanceSetting : Entity
{
    public int WarningAbsencePercent { get; set; }
    public int DenialAbsencePercent { get; set; }
    public int RiskAttendancePercent { get; set; }

    /// <summary>
    /// How long a QR check-in window stays open. A roll call is a minute or two; a lab
    /// session may want longer, so the TA sets it rather than the code.
    /// </summary>
    public int CheckInWindowMinutes { get; set; }

    /// <summary>
    /// How long one QR code stays current, in seconds. Short enough that a forwarded screenshot
    /// is useless, long enough that a room full of phones is not fighting the clock.
    /// </summary>
    public int CheckInRotateSeconds { get; set; } = DefaultCheckInRotateSeconds;

    /// <summary>
    /// How long after a session's start a QR confirmation still counts as on time. A scan inside
    /// this many minutes records "present"; a later one records "late". Policy for the whole
    /// installation, and the TA can still change any single row by hand on the sheet.
    /// </summary>
    public int CheckInLateGraceMinutes { get; set; } = DefaultCheckInLateGraceMinutes;

    /// <summary>
    /// Whether the absence notices go out by email. The in-system notification is the record;
    /// the mailbox is a second copy, so an administrator can stop the copies without touching
    /// the rows or the thresholds.
    /// </summary>
    public bool EmailNotificationsEnabled { get; set; } = true;
}

public sealed partial class AttendanceSetting
{
    /// <summary>The defaults the SRS proposed, used until an administrator saves a row.</summary>
    public const int DefaultWarningPercent = 15;
    public const int DefaultDenialPercent = 25;
    public const int DefaultRiskPercent = 75;
    public const int DefaultCheckInWindowMinutes = 20;
    public const int DefaultCheckInRotateSeconds = 30;
    public const int DefaultCheckInLateGraceMinutes = 15;

    /// <summary>The range the settings screen accepts for the late line.</summary>
    public const int MinCheckInLateGraceMinutes = 0;
    public const int MaxCheckInLateGraceMinutes = 120;

    /// <summary>The range the settings screen accepts for the rotation.</summary>
    public const int MinCheckInRotateSeconds = 15;
    public const int MaxCheckInRotateSeconds = 300;
    public const bool DefaultEmailNotificationsEnabled = true;

    public static class Errors
    {
        public static Error InvalidRange() =>
            new ValidationError(
                $"{nameof(AttendanceSetting)}.InvalidRange",
                "الحدود يجب أن تكون بين 1 و 100، وأن يكون حد الحرمان أكبر من حد الإنذار."
            );
    }
}
