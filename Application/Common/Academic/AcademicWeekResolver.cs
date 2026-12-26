namespace Application.Common.Academic;

/// <summary>
/// Shared academic-week resolver: the week number = weeks elapsed since the
/// term started (minimum 1). Single source of truth for the dashboard/agenda
/// code paths so staff and student views can never disagree.
/// A date outside the term's own start and end has no week at all, so callers
/// ask <see cref="IsOutsideTerm"/> first instead of showing a week 14 of 13.
/// </summary>
public static class AcademicWeekResolver
{
    public static int Resolve(DateOnly date, DateTimeOffset termStart)
    {
        var days = (date.ToDateTime(TimeOnly.MinValue) - termStart.Date).TotalDays;
        var week = (int)Math.Floor(days / 7) + 1;
        return Math.Max(week, 1);
    }

    /// <summary>True when the date falls before the term starts or after it ends.</summary>
    public static bool IsOutsideTerm(DateOnly date, DateTimeOffset termStart, DateTimeOffset termEnd) =>
        date.ToDateTime(TimeOnly.MinValue) < termStart.Date
        || date.ToDateTime(TimeOnly.MinValue) > termEnd.Date;
}
