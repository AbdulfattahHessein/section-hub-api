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
