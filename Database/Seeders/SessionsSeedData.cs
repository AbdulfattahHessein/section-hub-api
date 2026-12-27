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
                await context.ActualSectionSessions.AddAsync(session, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);

                // Marks that agree with the absence numbers: mostly present, and the same few
                // students absent often enough that the watch list has something true to show.
                for (var i = 0; i < studentIds.Count; i++)
                {
                    var absent = (i + week) % 9 == 0;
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
}
