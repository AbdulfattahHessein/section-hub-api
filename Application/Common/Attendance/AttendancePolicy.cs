namespace Application.Common.Attendance;

/// <summary>
/// The attendance thresholds in one place, because two different readers judge the same records:
/// the student who receives a warning, and the staff dashboard that screens for students at risk
/// (SRS §14: إنذار غياب → إشعار فوري للمعنيين).
/// </summary>
/// <remarks>
/// The two numbers are deliberately not the same. <see cref="WarningAbsencePercent"/> is the
/// student-facing line and follows the SRS §15 proposal (15% warning, 25% denial) — it is still
/// pending academic approval, and it is the single value to change once the regulation is
/// confirmed. <see cref="RiskAttendancePercent"/> is a staff screening filter, not a penalty.
/// Denial (الحرمان) is not implemented: withholding a student from an exam is an academic
/// decision, not a notification.
/// </remarks>
public static class AttendancePolicy
{
    /// <summary>
    /// The absence rate, in percent, that earns a student a warning
    /// (SRS §15, question 2: المقترح 15%/25%).
    /// </summary>
    public const int WarningAbsencePercent = 15;

    /// <summary>
    /// The attendance rate, in percent, below which the staff dashboard counts a student as at
    /// risk. A screening view for the TA, so it sits far later than the warning line.
    /// </summary>
    public const int RiskAttendancePercent = 75;

    /// <summary>
    /// Absence as a percentage of marked sessions. Late and excused count as attended — they are
    /// the student's presence and their documented absence, not a missed session.
    /// </summary>
    public static double AbsencePercent(int absent, int marked) =>
        marked <= 0 ? 0 : 100.0 * absent / marked;

    /// <summary>
    /// Attendance as a percentage of marked sessions. Late and excused count as attended, the
    /// same way <see cref="AbsencePercent"/> treats them: 100 minus the absence rate.
    /// </summary>
    public static int AttendancePercent(int attended, int marked) =>
        marked <= 0 ? 0 : (int)Math.Round(100.0 * attended / marked);

    /// <summary>True when <paramref name="absent"/> out of <paramref name="marked"/> reaches the warning line.</summary>
    public static bool ReachesWarningLine(int absent, int marked) =>
        ReachesLine(absent, marked, WarningAbsencePercent);

    /// <summary>
    /// True when this mark takes the student's term rate from below <paramref name="percent"/> to
    /// at or above it. The rate is absences against the term's teaching weeks — the same figure the
    /// student's card shows — so a warning can never quote a percentage the card contradicts.
    /// A student with nothing marked yet is at zero and cannot cross.
    /// </summary>
    public static bool CrossesTermLine(
        int absent,
        int absentAfter,
        int teachingWeeks,
        int marked,
        int markedAfter,
        int percent
    ) =>
        Common.Academic.TermWeeks.AbsencePercent(absentAfter, teachingWeeks, markedAfter) >= percent
        && Common.Academic.TermWeeks.AbsencePercent(absent, teachingWeeks, marked) < percent;

    /// <summary>True when the absence share reaches <paramref name="percent"/>.</summary>
    public static bool ReachesLine(int absent, int marked, int percent) =>
        marked > 0 && AbsencePercent(absent, marked) >= percent;

    /// <summary>
    /// True when this mark is the one that takes the student's rate to the line — the check is on
    /// the crossing, so a student absent above the line is not warned again for every session, and
    /// re-saving a mark that is already there changes nothing.
    /// </summary>
    /// <param name="marked">Sessions already marked for the student, as the records stand.</param>
    /// <param name="absent">Of those, how many are absences.</param>
    /// <param name="isNewRecord">Whether this mark is a record that does not exist yet.</param>
    /// <param name="wasAbsent">Whether the record already said absent.</param>
    /// <param name="isAbsentNow">Whether it says absent after this mark.</param>
    public static bool CrossesWarningLine(
        int marked,
        int absent,
        bool isNewRecord,
        bool wasAbsent,
        bool isAbsentNow
    ) => CrossesLine(marked, absent, isNewRecord, wasAbsent, isAbsentNow, WarningAbsencePercent);

    /// <inheritdoc cref="CrossesWarningLine"/>
    public static bool CrossesLine(
        int marked,
        int absent,
        bool isNewRecord,
        bool wasAbsent,
        bool isAbsentNow,
        int percent
    ) =>
        !ReachesLine(absent, marked, percent)
        && ReachesLine(
            absent + (isAbsentNow ? 1 : 0) - (wasAbsent ? 1 : 0),
            marked + (isNewRecord ? 1 : 0),
            percent
        );
}
