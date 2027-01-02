using Application.Common.Academic;
using Application.Modules.Sections.Sessions;
using Domain.Modules.Sections;
using Xunit;

namespace SectionHub.ApplicationTests.Academic;

/// <summary>
/// The day a rule is counted from is the faculty's, not the host's. The host runs on UTC, so
/// between midnight and 02:00 in Cairo (03:00 under daylight saving) the two disagree — and a
/// session that ended last night still reads as today's.
/// </summary>
public sealed class FacultyClockTests
{
    /// <summary>01:30 in Cairo on 2 January, which is still 23:30 on 1 January in UTC.</summary>
    private static readonly DateTimeOffset JustAfterCairoMidnight =
        new(2027, 1, 1, 23, 30, 0, TimeSpan.Zero);

    [Fact]
    public void The_facultys_date_is_a_day_ahead_of_utcs_just_after_midnight()
    {
        Assert.Equal(new DateOnly(2027, 1, 1), DateOnly.FromDateTime(JustAfterCairoMidnight.UtcDateTime));
        Assert.Equal(new DateOnly(2027, 1, 2), FacultyClock.Today(JustAfterCairoMidnight));
    }

    [Fact]
    public void Midday_reads_the_same_on_both_clocks()
    {
        var midday = new DateTimeOffset(2027, 1, 2, 10, 0, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2027, 1, 2), FacultyClock.Today(midday));
        Assert.Equal(DateOnly.FromDateTime(midday.UtcDateTime), FacultyClock.Today(midday));
    }

    [Fact]
    public void The_day_starts_at_cairo_midnight()
    {
        var start = FacultyClock.DayStart(JustAfterCairoMidnight);

        Assert.Equal(new DateTimeOffset(2027, 1, 2, 0, 0, 0, TimeSpan.FromHours(2)), start);
    }

    [Fact]
    public void A_session_that_ended_last_night_is_not_todays()
    {
        // The window the host clock got wrong: at 23:30 UTC on the 1st, Cairo is already on the
        // 2nd, so a session dated the 1st has passed — unless the rule asks the host instead.
        var sessionDate = new DateOnly(2027, 1, 1);

        var withFacultyClock = AttendanceStates.Of(
            SessionStatus.Scheduled,
            sessionDate,
            attendanceClosedAt: null,
            today: FacultyClock.Today(JustAfterCairoMidnight)
        );
        var withHostClock = AttendanceStates.Of(
            SessionStatus.Scheduled,
            sessionDate,
            attendanceClosedAt: null,
            today: DateOnly.FromDateTime(JustAfterCairoMidnight.UtcDateTime)
        );

        Assert.Equal(AttendanceStates.Pending, withFacultyClock);
        Assert.Equal(AttendanceStates.Upcoming, withHostClock);
    }
}
