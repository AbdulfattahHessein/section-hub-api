namespace Application.Common.Academic;

/// <summary>
/// The wall clock the faculty runs on.
/// </summary>
/// <remarks>
/// A session is stored as a date and a time of day with no offset, so anything that compares
/// "now" against a session's start has to build that instant in the faculty's own zone first: a
/// 10:00 session is 10:00 in Qena whatever the server's clock says, and Egypt's daylight saving
/// makes a fixed offset wrong for part of the year.
/// </remarks>
public static class FacultyClock
{
    /// <summary>
    /// Cairo, with the Windows id as a fallback for a host that names zones that way. A host
    /// that knows neither falls back to UTC rather than failing every request that reads it.
    /// </summary>
    public static readonly TimeZoneInfo Zone = ResolveZone();

    /// <summary>
    /// The faculty's own date right now. Every rule that asks "has this session's day passed?"
    /// reads it from here: the host runs on UTC, so its date is still yesterday until 02:00 in
    /// Cairo (03:00 under daylight saving), and a session that ended last night would still be
    /// counted as today's.
    /// </summary>
    public static DateOnly Today(DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Zone).DateTime);

    /// <summary>
    /// Midnight of the faculty's current day, as an instant: the boundary a daily record is
    /// counted from. Taken from the zone, not from the server's clock — a host runs on UTC, so
    /// its "today" closes at 03:00 in Cairo and a sign-in at one in the morning would be filed
    /// under the day that had already ended there.
    /// </summary>
    public static DateTimeOffset DayStart(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, Zone);
        return new DateTimeOffset(local.Date, local.Offset);
    }

    /// <summary>The instant a session starts, carrying the offset that day actually has.</summary>
    public static DateTimeOffset At(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, Zone.GetUtcOffset(local));
    }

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
}
