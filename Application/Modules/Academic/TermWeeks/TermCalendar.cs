using Domain.Modules.Academic;

namespace Application.Modules.Academic.TermWeeks;

/// <summary>
/// The term's weeks, derived from its own start and end — the same rule the UI
/// uses, so a week number means the same thing on every screen.
/// </summary>
public static class TermCalendar
{
    public sealed record Week(int Number, DateTimeOffset Start, DateTimeOffset End);

    /// <summary>The Saturday on or before <paramref name="date"/>: the first day of its week.</summary>
    public static DateTime StartOfWeek(DateTime date) =>
        date.AddDays(-(((int)date.DayOfWeek + 1) % 7));

    public static List<Week> Weeks(DateTimeOffset start, DateTimeOffset end)
    {
        var weeks = new List<Week>();
        if (end < start) return weeks;

        // A week runs Saturday to Friday here, so the first week starts on the Saturday on or
        // before the term's first day and the last one runs to its Friday: a term of thirteen
        // whole weeks then reads as thirteen weeks, not thirteen-and-a-bit.
        var cursor = StartOfWeek(start.Date);
        var last = end.Date;
        var number = 1;
        while (cursor <= last)
        {
            weeks.Add(
                new Week(
                    number,
                    new DateTimeOffset(cursor, start.Offset),
                    new DateTimeOffset(cursor.AddDays(6), start.Offset)
                )
            );
            cursor = cursor.AddDays(7);
            number += 1;
        }
        return weeks;
    }

    /// <summary>
    /// Teaching weeks: every generated week whose type is a plain teaching week.
    /// A holiday or an exam week stays in the table and keeps its number, it just
    /// does not count toward the denominator.
    /// </summary>
    public static int TeachingWeeks(
        DateTimeOffset start,
        DateTimeOffset end,
        IEnumerable<(int WeekNumber, TermWeekType Type)> overrides
    )
    {
        var typed = overrides.ToDictionary(x => x.WeekNumber, x => x.Type);
        return Weeks(start, end)
            .Count(w => !typed.TryGetValue(w.Number, out var type) || type.IsTeaching());
    }
}
