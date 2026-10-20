using Domain.Modules.Sections;
using Xunit;

namespace SectionHub.ApplicationTests.Attendance;

/// <summary>
/// Attendance is evidence that a meeting took place. A cancelled session never did, so marking
/// it would record a meeting the section did not have — the rule lives on the session itself so
/// every writing path (single mark, mark-all, any future one) asks the same question.
/// </summary>
public sealed class SessionAttendanceTests
{
    [Theory]
    [InlineData(SessionStatus.Scheduled)]
    [InlineData(SessionStatus.Rescheduled)]
    [InlineData(SessionStatus.Makeup)]
    [InlineData(SessionStatus.Completed)]
    public void A_live_session_accepts_attendance(SessionStatus status)
    {
        var session = new ActualSectionSession { Status = status };

        Assert.True(session.AcceptsAttendance);
    }

    [Fact]
    public void A_cancelled_session_is_history()
    {
        var session = new ActualSectionSession { Status = SessionStatus.Cancelled };

        Assert.False(session.AcceptsAttendance);
    }
}
