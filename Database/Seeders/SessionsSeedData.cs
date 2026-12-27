using System.Text;
using Application.Database;
using Domain.Modules.Attendance;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

/// <summary>
/// Demo sessions (week 1, Scheduled) for S1/S2 plus Present attendance for
/// enrolled students. Idempotent: skips existing sessions/records.
/// </summary>
internal static class SessionsSeedData
{
    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        // Every section that has staff and a slot gets the weeks that have actually passed, so a
        // TA or an admin opening any screen sees a term in progress rather than one row. Dates are
        // computed from the Saturday-to-Friday grid, so a session's stored week and the week its
        // date falls in are always the same number.
        var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);

        // Who misses what, decided once from stable keys so a re-seed tells the same story.
        var absencePlan = await BuildAbsencePlanAsync(context, cancellationToken);

        var sections = await context
            .Sections.Include(x => x.Staff)
            .Include(x => x.ScheduleSlots)
            .Include(x => x.CourseOffering)
                .ThenInclude(x => x.Term)
            .Where(x => x.Staff.Any(staff => staff.IsPrimary) && x.ScheduleSlots.Any())
            .ToListAsync(cancellationToken);

        foreach (var section in sections)
        {
            var primary = section.Staff.SingleOrDefault(x => x.IsPrimary);
            var slot = section.ScheduleSlots.FirstOrDefault();
            if (primary is null || slot is null)
                continue;

            var termStart = section.CourseOffering.Term.StartDate.Date;
            var termEnd = section.CourseOffering.Term.EndDate.Date;
            var gridStart = Application.Modules.Academic.TermWeeks.TermCalendar.StartOfWeek(termStart);

            var studentIds = await context
                .SectionEnrollments.Where(x => x.SectionId == section.Id)
                .Select(x => x.StudentId)
                .ToListAsync(cancellationToken);

            // How many weeks this section's term runs to: the sign-off line is drawn from the
            // end of it, not from today, so a finished term still leaves its last week open.
            var totalWeeks = 0;
            for (var w = 1; ; w++)
            {
                var start = gridStart.AddDays((w - 1) * 7);
                var startDate = DateOnly.FromDateTime(start);
                if (startDate > today || startDate > DateOnly.FromDateTime(termEnd))
                    break;
                totalWeeks = w;
            }

            for (var week = 1; ; week++)
            {
                var weekStart = gridStart.AddDays((week - 1) * 7);
                var weekEnd = weekStart.AddDays(6);

                var weekStartDate = DateOnly.FromDateTime(weekStart);
                var termEndDate = DateOnly.FromDateTime(termEnd);

                // Past weeks only: a session in the future has no attendance to show.
                if (weekStartDate > today || weekStartDate > termEndDate)
                    break;

                var date = weekStartDate > termEndDate ? termEndDate : weekStartDate;
                if (date > today)
                    break;

                var exists = await context.ActualSectionSessions.AnyAsync(
                    x =>
                        x.SectionId == section.Id
                        && x.WeekNumber == week
                        && x.Status != SessionStatus.Cancelled,
                    cancellationToken
                );
                if (exists)
                    continue;

                var session = new ActualSectionSession
                {
                    SectionId = section.Id,
                    WeekNumber = week,
                    VenueId = slot.VenueId,
                    Date = date,
                    StartTime = slot.StartTime,
                    EndTime = slot.EndTime,
                    OriginalTA_Id = primary.TA_UserId,
                    EffectiveTA_Id = primary.TA_UserId,
                    Status = SessionStatus.Scheduled,
                    ChangeReason = null,
                };

                // Sign-off history: a demo where every session is still open reads as a system
                // nobody ever used. Everything older than the last fortnight is signed off; the
                // two most recent weeks stay open, which is the queue a TA actually works through.
                var signedOff = week <= totalWeeks - 1;
                if (signedOff)
                {
                    session.AttendanceClosedAt = new DateTimeOffset(
                        date.ToDateTime(new TimeOnly(18, 0)),
                        TimeSpan.Zero
                    );
                    session.AttendanceClosedBy_Id = primary.TA_UserId;
                }
                await context.ActualSectionSessions.AddAsync(session, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);

                // Marks that agree with the absence numbers: mostly present, and the same few
                // students absent often enough that the watch list has something true to show.
                for (var i = 0; i < studentIds.Count; i++)
                {
                    var absent =
                        absencePlan.TryGetValue(studentIds[i], out var missedWeeks)
                        && missedWeeks.Contains(week);
                    await context.AttendanceRecords.AddAsync(
                        new AttendanceRecord
                        {
                            ActualSectionSessionId = session.Id,
                            StudentId = studentIds[i],
                            Status = absent ? AttendanceStatus.Absent : AttendanceStatus.Present,
                            IsGuest = false,
                            HomeSectionId = null,
                            ExcusedReason = null,
                        },
                        cancellationToken
                    );
                }

                await context.SaveChangesAsync(cancellationToken);
            }
        }
    }

    /// <summary>
    /// Which weeks each student misses, drawn once per seed from a key that survives a reset:
    /// the address, not the generated id. Two students carry the absence story (one far past
    /// the denial line, one just past the warning line) and everyone else misses a single week
    /// at most, which is under the 15% warning line. The point is that the dashboard tile and
    /// the watch list read the same number after every reset, instead of drifting with the ids.
    /// </summary>
    private static async Task<Dictionary<Guid, HashSet<int>>> BuildAbsencePlanAsync(
        IAppDbContext context,
        CancellationToken cancellationToken
    )
    {
        var students = await context
            .Users.AsNoTracking()
            .Where(x => x.UserType == UserType.Student && x.Email != null)
            .OrderBy(x => x.Email)
            .Select(x => new { x.Id, x.Email })
            .ToListAsync(cancellationToken);

        var ranked = students
            .Select(x => new { x.Id, x.Email, Rank = StableText(x.Email!) })
            .OrderBy(x => x.Rank)
            .ThenBy(x => x.Email)
            .ToList();

        var plan = new Dictionary<Guid, HashSet<int>>();

        // Four missed weeks of thirteen is ~31%; three is ~23%. One at each line, so the watch
        // list shows a denial and a warning rather than two of the same.
        var heavy = new[] { new[] { 3, 6, 9, 12 }, new[] { 4, 8, 11 } };
        for (var i = 0; i < ranked.Count && i < heavy.Length; i++)
            plan[ranked[i].Id] = heavy[i].ToHashSet();

        foreach (var student in ranked.Skip(heavy.Length))
        {
            var draw = StableText(student.Email + ":week");
            if (draw % 5 != 0)
                continue;

            plan[student.Id] = [2 + draw % 11];
        }

        return plan;
    }

    /// <summary>
    /// Deterministic 0-999 draw for a string. FNV-1a alone is not enough: the seeded addresses
    /// differ in their last characters only, so the splitmix64 finalizer spreads the buckets.
    /// </summary>
    private static int StableText(string value)
    {
        unchecked
        {
            var hash = 1469598103934665603UL;
            foreach (var b in Encoding.UTF8.GetBytes(value))
            {
                hash ^= b;
                hash *= 1099511628211UL;
            }
            hash ^= hash >> 30;
            hash *= 0xBF58476D1CE4E5B9UL;
            hash ^= hash >> 27;
            hash *= 0x94D049BB133111EBUL;
            hash ^= hash >> 31;
            return (int)(hash % 1000);
        }
    }
}
