using Application.Modules.Attendance.Attendance;
using Domain.Modules.Sections;
using Xunit;

namespace SectionHub.ApplicationTests.Attendance;

/// <summary>
/// A signed-off sheet is frozen: the rate published to students must not move under their feet.
/// The state lives on the session (a timestamp, not a status) because "the meeting happened" and
/// "the sheet was approved" are two different facts — a session can be completed and still be
/// waiting for its attendance.
/// </summary>
public sealed class AttendanceSignOffTests
{
    [Fact]
    public void A_new_session_is_open_for_attendance()
    {
        var session = new ActualSectionSession { Status = SessionStatus.Completed };

        Assert.False(session.IsAttendanceClosed);
        Assert.True(session.AcceptsAttendance);
    }

    [Fact]
    public void A_signed_off_session_is_closed_but_still_a_meeting()
    {
        var session = new ActualSectionSession
        {
            Status = SessionStatus.Scheduled,
            AttendanceClosedAt = DateTimeOffset.UtcNow,
        };

        Assert.True(session.IsAttendanceClosed);
        Assert.True(session.AcceptsAttendance);
    }

    [Fact]
    public void Reopening_without_a_reason_is_rejected()
    {
        var result = new ReopenSessionAttendance.Validator()
            .Validate(new ReopenSessionAttendance.Command(Guid.NewGuid(), "   "));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Reopening_with_a_reason_is_valid()
    {
        var result = new ReopenSessionAttendance.Validator()
            .Validate(new ReopenSessionAttendance.Command(Guid.NewGuid(), "حضور الطالب وصل متأخرًا"));

        Assert.True(result.IsValid);
    }
}
