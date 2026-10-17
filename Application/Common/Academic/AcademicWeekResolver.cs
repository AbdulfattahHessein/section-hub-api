namespace Application.Common.Academic;

/// <summary>
/// Shared academic-week resolver: the week number = weeks elapsed since the
/// term started (minimum 1). Single source of truth for the dashboard/agenda
/// code paths so staff and student views can never disagree.
/// </summary>
public static class AcademicWeekResolver
{
    public static int Resolve(DateOnly date, DateTimeOffset termStart)
    {
        var days = (date.ToDateTime(TimeOnly.MinValue) - termStart.Date).TotalDays;
        var week = (int)Math.Floor(days / 7) + 1;
        return Math.Max(week, 1);
    }
}
