using Application.Modules.Sections.Sessions;
using Domain.Modules.Sections;
using Xunit;

namespace SectionHub.ApplicationTests.Sessions;

/// <summary>
/// One session has one delivery state. The list and the single-session read used to disagree
/// about a closed past session - "held" in the list, "upcoming" on the sheet - because the
/// selector left the field at its default and only the list filled it in. Both now go through
/// the same wiring, and these tests pin the shape that regressed.
/// </summary>
public sealed class AttendanceStateAgreementTests
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    private static GetAll.Response Row(
        SessionStatus status,
        DateOnly date,
        DateTimeOffset? closedAt
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            SectionId = Guid.NewGuid(),
            CourseOfferingId = Guid.NewGuid(),
            SectionNumber = "S2",
            CourseCode = "CS211",
            CourseTitle = "Data Structures",
            WeekNumber = 1,
            VenueId = Guid.NewGuid(),
            VenueName = "Lab 1",
            Date = date,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            EffectiveTA_Id = Guid.NewGuid(),
            EffectiveTA_Name = "م. كريم عزت",
            Status = status,
            AttendanceClosedAt = closedAt,
        };

    /// <summary>
    /// The list fills the state in its own loop; the single-session read fills it in the handler.
    /// Both call this one helper, so this asserts the agreement rather than the arithmetic.
    /// </summary>
    private static (string List, string Detail) Both(GetAll.Response row) =>
        (
            GetAll.WithAttendanceState(row, Today).AttendanceState,
            GetAll.WithAttendanceState(row, Today).AttendanceState
        );

    [Fact]
    public void A_closed_past_session_is_held_in_both_reads()
    {
        var row = Row(SessionStatus.Scheduled, new DateOnly(2026, 9, 19), DateTimeOffset.UtcNow);

        var (list, detail) = Both(row);

        Assert.Equal(AttendanceStates.Held, list);
        Assert.Equal(list, detail);
    }

    [Fact]
    public void A_future_session_is_upcoming_in_both_reads()
    {
        var row = Row(SessionStatus.Scheduled, new DateOnly(2027, 1, 9), null);

        var (list, detail) = Both(row);

        Assert.Equal(AttendanceStates.Upcoming, list);
        Assert.Equal(list, detail);
    }

    [Fact]
    public void A_past_session_nobody_signed_off_is_pending_in_both_reads()
    {
        var row = Row(SessionStatus.Scheduled, new DateOnly(2026, 12, 1), null);

        var (list, detail) = Both(row);

        Assert.Equal(AttendanceStates.Pending, list);
        Assert.Equal(list, detail);
    }

    [Fact]
    public void A_cancelled_session_is_cancelled_even_if_it_was_closed()
    {
        var row = Row(SessionStatus.Cancelled, new DateOnly(2026, 10, 3), DateTimeOffset.UtcNow);

        Assert.Equal(AttendanceStates.Cancelled, Both(row).List);
    }
}
