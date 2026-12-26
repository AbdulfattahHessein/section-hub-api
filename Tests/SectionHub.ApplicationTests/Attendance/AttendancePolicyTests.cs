using Application.Common.Attendance;
using Xunit;

namespace SectionHub.ApplicationTests.Attendance;

/// <summary>
/// Two readers judge the same attendance records: the student's warning and the dashboard's risk
/// list. The line between them is a policy number, and the crossing rule is what keeps a warning
/// from being sent again every time the student misses another session.
/// </summary>
public sealed class AttendancePolicyTests
{
    [Fact]
    public void Absence_is_a_share_of_the_marked_sessions()
    {
        Assert.Equal(15, AttendancePolicy.AbsencePercent(3, 20));
        Assert.Equal(0, AttendancePolicy.AbsencePercent(0, 0));
        Assert.Equal(0, AttendancePolicy.AbsencePercent(5, 0));
    }

    [Fact]
    public void Attendance_is_the_share_of_marked_sessions_that_were_attended()
    {
        Assert.Equal(85, AttendancePolicy.AttendancePercent(17, 20));
        Assert.Equal(100, AttendancePolicy.AttendancePercent(20, 20));
        Assert.Equal(0, AttendancePolicy.AttendancePercent(0, 20));
    }

    [Fact]
    public void A_student_with_nothing_marked_has_no_attendance_rate()
    {
        Assert.Equal(0, AttendancePolicy.AttendancePercent(0, 0));
    }

    [Fact]
    public void The_warning_line_is_reached_when_the_rate_equals_it()
    {
        Assert.False(AttendancePolicy.ReachesWarningLine(2, 20));
        Assert.True(AttendancePolicy.ReachesWarningLine(3, 20));
        Assert.True(AttendancePolicy.ReachesWarningLine(4, 20));
    }

    [Fact]
    public void A_student_with_nothing_marked_is_never_warned()
    {
        Assert.False(AttendancePolicy.ReachesWarningLine(0, 0));
    }

    [Fact]
    public void The_first_absence_of_a_student_with_no_history_crosses_the_line()
    {
        // 1 of 1 is 100%: the policy is about the share, not the count.
        Assert.True(
            AttendancePolicy.CrossesWarningLine(
                marked: 0,
                absent: 0,
                isNewRecord: true,
                wasAbsent: false,
                isAbsentNow: true
            )
        );
    }

    [Fact]
    public void The_mark_that_takes_the_student_to_the_line_is_the_one_that_warns()
    {
        // 10 marked with none absent: this absence makes it 1 of 11 — 9%, still short.
        Assert.False(
            AttendancePolicy.CrossesWarningLine(10, 0, isNewRecord: true, wasAbsent: false, true)
        );

        // 5 of 20 is 25%: already over, so this mark is not the crossing.
        Assert.False(
            AttendancePolicy.CrossesWarningLine(20, 5, isNewRecord: true, wasAbsent: false, true)
        );

        // 1 of 10 is 10%; this mark makes it 2 of 11 — 18%, the crossing.
        Assert.True(
            AttendancePolicy.CrossesWarningLine(10, 1, isNewRecord: true, wasAbsent: false, true)
        );
    }

    [Fact]
    public void Saving_the_same_absence_again_warns_nobody_twice()
    {
        // The record already says absent and is already counted: the rate does not move.
        Assert.False(
            AttendancePolicy.CrossesWarningLine(20, 3, isNewRecord: false, wasAbsent: true, true)
        );
    }

    [Fact]
    public void Correcting_an_absence_to_attendance_never_warns()
    {
        Assert.False(
            AttendancePolicy.CrossesWarningLine(
                marked: 20,
                absent: 4,
                isNewRecord: false,
                wasAbsent: true,
                isAbsentNow: false
            )
        );
    }

    [Fact]
    public void The_dashboard_screens_later_than_it_warns()
    {
        // A warning that arrives at the same moment as the staff view would be no warning at all.
        Assert.True(
            AttendancePolicy.WarningAbsencePercent < 100 - AttendancePolicy.RiskAttendancePercent
        );
    }

    [Fact]
    public void The_denial_line_is_stricter_than_the_warning_line()
    {
        // 3 of 20 = 15%: warns, does not deny. 5 of 20 = 25%: denies.
        Assert.True(AttendancePolicy.ReachesLine(3, 20, 15));
        Assert.False(AttendancePolicy.ReachesLine(3, 20, 25));
        Assert.True(AttendancePolicy.ReachesLine(5, 20, 25));
    }

    [Fact]
    public void A_custom_line_uses_its_own_crossing()
    {
        // 4 of 19 already marked (21%) and this new absence makes 5 of 20: the 25% crossing.
        Assert.True(
            AttendancePolicy.CrossesLine(19, 4, isNewRecord: true, wasAbsent: false, true, 25)
        );

        // Already above 25%: no second crossing for every further absence.
        Assert.False(
            AttendancePolicy.CrossesLine(20, 5, isNewRecord: true, wasAbsent: false, true, 25)
        );
    }

    /// <summary>
    /// The warning rate is the term's rate: absences over teaching weeks, the figure the student's
    /// own card shows. 13 teaching weeks means 2 absences reach 15% and 1 does not.
    /// </summary>
    [Fact]
    public void The_term_line_is_crossed_at_two_absences_in_thirteen_weeks_and_not_at_one()
    {
        const int weeks = 13;

        // One absence of thirteen weeks is 7.7% — under the line.
        Assert.False(AttendancePolicy.CrossesTermLine(0, 1, weeks, 0, 1, 15));

        // Two is 15.4% — over it, and this is the mark that crosses.
        Assert.True(AttendancePolicy.CrossesTermLine(1, 2, weeks, 1, 2, 15));

        // The percentage the message quotes is the one the crossing tested.
        Assert.Equal(8, Application.Common.Academic.TermWeeks.AbsencePercent(1, weeks, 1));
        Assert.Equal(15, Application.Common.Academic.TermWeeks.AbsencePercent(2, weeks, 2));
    }

    [Fact]
    public void A_student_already_over_the_line_is_not_warned_again()
    {
        Assert.False(AttendancePolicy.CrossesTermLine(2, 3, 13, 2, 3, 15));
        Assert.False(AttendancePolicy.CrossesTermLine(3, 4, 13, 3, 4, 15));
    }

    [Fact]
    public void The_denial_line_is_crossed_at_four_absences_in_thirteen_weeks()
    {
        // 3 of 13 is 23%, 4 of 13 is 30.8% — the mark that reaches 25% is the fourth.
        Assert.False(AttendancePolicy.CrossesTermLine(2, 3, 13, 2, 3, 25));
        Assert.True(AttendancePolicy.CrossesTermLine(3, 4, 13, 3, 4, 25));
    }
}
