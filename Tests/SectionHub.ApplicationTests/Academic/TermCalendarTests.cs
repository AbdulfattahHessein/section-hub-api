using Application.Modules.Academic.TermWeeks;
using Xunit;

namespace SectionHub.ApplicationTests.Academic;

/// <summary>
/// The week runs Saturday to Friday, so the count comes from the term's own dates and nothing
/// else. These two terms are the ones the faculty gave: thirteen weeks and twenty-one.
/// </summary>
public sealed class TermCalendarTests
{
    private static DateTimeOffset D(int year, int month, int day) =>
        new(new DateTime(year, month, day), TimeSpan.Zero);

    [Fact]
    public void Term_one_is_thirteen_weeks_from_a_saturday_to_a_friday()
    {
        var weeks = TermCalendar.Weeks(D(2026, 9, 19), D(2026, 12, 18));

        Assert.Equal(13, weeks.Count);
        Assert.Equal(new DateTime(2026, 9, 19), weeks[0].Start.Date);
        Assert.Equal(DayOfWeek.Saturday, weeks[0].Start.DayOfWeek);
        Assert.Equal(new DateTime(2026, 12, 18), weeks[^1].End.Date);
        Assert.Equal(DayOfWeek.Friday, weeks[^1].End.DayOfWeek);
        Assert.Equal(13, TermCalendar.TeachingWeeks(D(2026, 9, 19), D(2026, 12, 18), []));
    }

    [Fact]
    public void Term_two_is_twenty_one_weeks_from_a_saturday_to_a_friday()
    {
        var weeks = TermCalendar.Weeks(D(2027, 2, 6), D(2027, 7, 2));

        Assert.Equal(21, weeks.Count);
        Assert.Equal(DayOfWeek.Saturday, weeks[0].Start.DayOfWeek);
        Assert.Equal(new DateTime(2027, 7, 2), weeks[^1].End.Date);
        Assert.Equal(DayOfWeek.Friday, weeks[^1].End.DayOfWeek);
    }

    [Theory]
    [InlineData(2026, 9, 20)] // a Sunday
    [InlineData(2026, 9, 21)] // a Monday
    [InlineData(2026, 9, 24)] // a Thursday
    public void A_term_that_starts_mid_week_still_begins_on_the_saturday(int y, int m, int d)
    {
        var weeks = TermCalendar.Weeks(D(y, m, d), D(2026, 12, 17));

        Assert.Equal(new DateTime(2026, 9, 19), weeks[0].Start.Date);
        Assert.Equal(DayOfWeek.Saturday, weeks[0].Start.DayOfWeek);
        Assert.All(weeks, w => Assert.Equal(DayOfWeek.Saturday, w.Start.DayOfWeek));
        Assert.All(weeks, w => Assert.Equal(6, (w.End.Date - w.Start.Date).Days));
    }

    [Fact]
    public void A_holiday_week_keeps_its_number_and_leaves_the_count()
    {
        var teaching = TermCalendar.TeachingWeeks(
            D(2026, 9, 19),
            D(2026, 12, 18),
            [(5, Domain.Modules.Academic.TermWeekType.Holiday)]
        );

        Assert.Equal(12, teaching);
    }
}
