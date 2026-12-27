using Application.Database;
using Domain.Modules.Attendance;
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
                    var absent = IsAbsent(studentIds[i], week);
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
    /// A student's absence profile, stable across runs and spread like a real cohort: most
    /// students miss almost nothing, a few miss a lot. The old pattern absent every ninth
    /// student-week put a third of the faculty past the warning line, which makes the rule
    /// itself look broken instead of the attendance.
    /// </summary>
    private static bool IsAbsent(Guid studentId, int week)
    {
        var bucket = Stable(studentId, 0) % 100;
        var rate = bucket < 82 ? 2 : bucket < 92 ? 8 : 30;
        return Stable(studentId, week) % 100 < rate;
    }

    /// <summary>
    /// Deterministic 0-999 draw for a student and a week. FNV-1a alone is not enough here: the
    /// seeded ids share a long prefix, so neighbouring ids hashed alike and nearly every student
    /// landed in the same bucket. The splitmix64 finalizer spreads them.
    /// </summary>
    private static int Stable(Guid id, int salt)
    {
        unchecked
        {
            var hash = 1469598103934665603UL;
            foreach (var b in id.ToByteArray())
            {
                hash ^= b;
                hash *= 1099511628211UL;
            }
            hash ^= (ulong)(uint)salt * 0x9E3779B97F4A7C15UL;
            hash ^= hash >> 30;
            hash *= 0xBF58476D1CE4E5B9UL;
            hash ^= hash >> 27;
            hash *= 0x94D049BB133111EBUL;
            hash ^= hash >> 31;
            return (int)(hash % 1000);
        }
    }
}
