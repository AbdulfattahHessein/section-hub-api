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
