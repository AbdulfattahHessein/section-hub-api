using Application.Database;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Warnings;

/// <summary>
/// When the weekly absence-warning pass runs, and whether today is a day it should.
/// </summary>
/// <remarks>
/// Friday is the quiet day in the Egyptian week: the week's sessions are behind everyone and the
/// next one has not started, so a warning sent that morning is read before the student walks into
/// the next class. The hour is fixed here rather than in settings because the run is a property of
/// the product, not of a term; if it ever needs to move, this is the one line to change.
/// </remarks>
public static class AbsenceWarningSchedule
{
    /// <summary>The local hour the pass runs at, on Fridays.</summary>
    public const int RunHourLocal = 7;

    /// <summary>Friday, as the day-of-week number the .NET calendar uses.</summary>
    public const DayOfWeek RunDay = DayOfWeek.Friday;

    /// <summary>
    /// The clock the hour is read in. Cairo is where the people using this system are, and a
    /// server in another zone must not turn "Friday morning" into Thursday night.
    /// </summary>
    public static readonly TimeZoneInfo Zone = ResolveZone();

    private static TimeZoneInfo ResolveZone()
    {
        foreach (var id in new[] { "Africa/Cairo", "Egypt Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        return TimeZoneInfo.Utc;
    }

    /// <summary>The local wall clock at an instant.</summary>
    public static DateTimeOffset ToLocal(DateTimeOffset now) =>
        TimeZoneInfo.ConvertTime(now, Zone);

    /// <summary>
    /// True when this run has not happened yet today, today is the run day, the hour has come,
    /// and a term is running. Anything else is a no-op: a recycled app asking again in the same
    /// hour must not send twice, and a pass over a finished term warns about data nobody can act on.
    /// </summary>
    public static bool IsDue(DateTimeOffset now, DateOnly? lastRunOn, bool termActive)
    {
        var local = ToLocal(now);
        if (!termActive)
            return false;
        if (local.DayOfWeek != RunDay)
            return false;
        if (local.Hour < RunHourLocal)
            return false;

        var today = DateOnly.FromDateTime(local.DateTime);
        return lastRunOn is null || lastRunOn.Value < today;
    }

    /// <summary>The next moment the pass would run, for the screen that shows the schedule.</summary>
    public static DateTimeOffset NextRun(DateTimeOffset now)
    {
        var local = ToLocal(now);
        var days = ((int)RunDay - (int)local.DayOfWeek + 7) % 7;
        var next = local.Date.AddDays(days).AddHours(RunHourLocal);

        if (days == 0 && local.Hour >= RunHourLocal)
            next = next.AddDays(7);

        return new DateTimeOffset(next, Zone.GetUtcOffset(next));
    }

    /// <summary>Whether any term covers today — the pass only speaks while a term is running.</summary>
    public static async Task<bool> TermActiveAsync(IAppDbContext context, DateOnly today, CancellationToken ct)
    {
        var start = new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var end = new DateTimeOffset(today.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        return await context
            .Terms.AsNoTracking()
            .AnyAsync(t => t.StartDate <= end && t.EndDate >= start, ct);
    }
}
