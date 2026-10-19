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
    public void The_dashboard_screens_later_than_it_warns()
    {
        // A warning that arrives at the same moment as the staff view would be no warning at all.
        Assert.True(
            AttendancePolicy.WarningAbsencePercent < 100 - AttendancePolicy.RiskAttendancePercent
        );
    }
}
