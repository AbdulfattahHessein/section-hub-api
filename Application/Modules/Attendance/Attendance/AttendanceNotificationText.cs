using Application.Common.Formatting;

namespace Application.Modules.Attendance.Attendance;

/// <summary>
/// The words of an absence warning, kept apart from the handler that sends it so the exact
/// sentence a student and a TA receive can be read and asserted without a database.
/// </summary>
/// <remarks>
/// One mark, two readers: the student is spoken to ("بلغت نسبة غيابك"), the section's staff is
/// spoken about ("بلغت نسبة غياب …"). The figure is always the term's: absences against the
/// teaching weeks, the same fraction the absence page shows, written in Arabic-Indic digits so
/// the notification and the screen behind it cannot look like two different numbers.
/// </remarks>
public static class AttendanceNotificationText
{
    /// <summary>The student's title: a plain warning, or the severe one once the denial line is crossed.</summary>
    public static string StudentTitle(bool isDenial) => isDenial ? "إنذار حرمان" : "تنبيه غياب";

    /// <summary>The staff title, which names whose absence it is.</summary>
    public static string StaffTitle(bool isDenial) => isDenial ? "إنذار حرمان طالب" : "إنذار غياب طالب";

    /// <summary>Naming the course is not decoration: a student sits in several sections,
    /// so "سكشن S1" alone could be any of them.</summary>
    /// <summary>The shape the absence page uses: ٢ غياب من ١٣ أسبوع = ١٥% من الترم.</summary>
    public static string Fraction(int absent, int teachingWeeks, int percent) =>
        $"{DisplayNumber.Of(absent)} غياب من {DisplayNumber.Of(teachingWeeks)} أسبوع"
        + $" = {DisplayNumber.Of(percent)}% من الترم";

    /// <summary>What the student reads: second person, their own rate, and the next step if it is severe.</summary>
    public static string Student(
        string courseLabel,
        string sectionNumber,
        int absent,
        int teachingWeeks,
        int percent,
        bool isDenial
    ) =>
        $"بلغت نسبة غيابك في {courseLabel} — سكشن {sectionNumber}:"
        + $" {Fraction(absent, teachingWeeks, percent)}."
        + (isDenial ? " وصلت لنطاق الحرمان — تواصل مع معيد السكشن فوراً." : string.Empty);

    /// <summary>What the section's staff reads: third person, the student named, and the sheet to open.</summary>
    public static string Staff(
        string studentName,
        string courseLabel,
        string sectionNumber,
        int absent,
        int teachingWeeks,
        int percent,
        bool isDenial
    ) =>
        isDenial
            ? $"وصل {studentName} إلى نطاق الحرمان في {courseLabel} — سكشن {sectionNumber}:"
                + $" {Fraction(absent, teachingWeeks, percent)}. راجع كشف الحضور."
            : $"بلغت نسبة غياب {studentName} في {courseLabel} — سكشن {sectionNumber}"
                + $" {DisplayNumber.Of(percent)}% من الترم:"
                + $" {DisplayNumber.Of(absent)} غياب من {DisplayNumber.Of(teachingWeeks)} أسبوع."
                + " راجع كشف الحضور.";
}
