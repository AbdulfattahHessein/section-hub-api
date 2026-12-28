using Application.Common.Academic;
using Application.Common.Formatting;

namespace Application.Modules.Attendance.Attendance;

/// <summary>
/// One attendance notice as the old rule wrote it, and what it has to say now.
/// </summary>
/// <remarks>
/// The first version of the warning divided absences by the sessions marked so far, so a student
/// one absence into the term was told 50%, and a TA was sent an إنذار حرمان for a rate that, against
/// the term's thirteen weeks, was 8%. The rows those notices live in are still in people's feeds.
/// They cannot be deleted without erasing what was sent, and they cannot be left as they are
/// without the TA acting on a penalty that is not due — so they are rewritten from their own data,
/// and where the claim they made is no longer true, the claim is withdrawn in the text itself.
/// </remarks>
public sealed record OldNotice(
    string StudentName,
    string SectionNumber,
    int Absent,
    int TeachingWeeks,
    bool WasStaffCopy,
    bool ClaimedDenial
);

/// <summary>What the notice says now, and whether the severe claim it made had to be withdrawn.</summary>
public sealed record RewrittenNotice(string Title, string Message, bool ClaimWithdrawn, int Percent);

public static class AttendanceNoticeRewrite
{
    public static RewrittenNotice Rewrite(
        OldNotice old,
        int denialPercent,
        string courseLabel = ""
    )
    {
        var percent = TermWeeks.AbsencePercent(old.Absent, old.TeachingWeeks, old.Absent);

        // The claim survives only if the corrected figure still reaches the line it named.
        var stillDenial = old.ClaimedDenial && percent >= denialPercent;

        var title = old.WasStaffCopy
            ? AttendanceNotificationText.StaffTitle(stillDenial)
            : AttendanceNotificationText.StudentTitle(stillDenial);

        var message = old.WasStaffCopy
            ? AttendanceNotificationText.Staff(
                old.StudentName,
                courseLabel,
                old.SectionNumber,
                old.Absent,
                old.TeachingWeeks,
                percent,
                stillDenial
            )
            : AttendanceNotificationText.Student(
                courseLabel,
                old.SectionNumber,
                old.Absent,
                old.TeachingWeeks,
                percent,
                stillDenial
            );

        var withdrawn = old.ClaimedDenial && !stillDenial;
        if (withdrawn)
            message +=
                $" صُحّح هذا الإشعار: النسبة القديمة كانت على الجلسات المنعقدة،"
                + $" والنسبة على أسابيع الترم {DisplayNumber.Of(percent)}٪، ولم تبلغ حد الحرمان.";

        return new RewrittenNotice(title, message, withdrawn, percent);
    }
}
