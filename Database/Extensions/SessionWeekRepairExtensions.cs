using Application.Database;
using Application.Modules.Academic.TermWeeks;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Database.Extensions;

/// <summary>
/// A session stores a week number, and the term's dates also imply one. When the two disagree the
/// date wins: the number is recomputed from the Saturday-to-Friday grid, so the sheet cannot print
/// "الأسبوع ١" over a date that belongs to week 3. Idempotent — a repaired row already agrees.
/// </summary>
public static class SessionWeekRepairExtensions
{
    public static async Task ApplySessionWeekRepairAsync(this IApplicationBuilder app)
    {
        using var scope = app.ApplicationServices.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<IAppDbContext>>();

        try
        {
            var sessions = await db
                .ActualSectionSessions.Select(s => new
                {
                    s.Id,
                    s.WeekNumber,
                    s.Date,
                    TermStart = s.Section.CourseOffering.Term.StartDate,
                    TermEnd = s.Section.CourseOffering.Term.EndDate,
                })
                .ToListAsync();

            var repaired = 0;
            foreach (var session in sessions)
            {
                var date = session.Date.ToDateTime(TimeOnly.MinValue);
                if (date < session.TermStart.Date || date > session.TermEnd.Date)
                    continue; // outside the term: the sheet says so rather than inventing a week

                var gridStart = TermCalendar.StartOfWeek(session.TermStart.Date);
                var week = (session.Date.DayNumber - DateOnly.FromDateTime(gridStart).DayNumber) / 7 + 1;
                if (week == session.WeekNumber)
                    continue;

                var row = await db.ActualSectionSessions.FindAsync(session.Id);
                if (row is null)
                    continue;

                row.WeekNumber = week;
                repaired++;
            }

            if (repaired > 0)
            {
                await db.SaveChangesAsync();
                logger.LogWarning(
                    "Session weeks recomputed from their dates: {Repaired} rows.",
                    repaired
                );
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Session week repair failed.");
        }
    }
}
