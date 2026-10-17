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
        var offering = await context
            .CourseOfferings.Include(x => x.Course)
            .Include(x => x.Term)
                .ThenInclude(x => x.AcademicYear)
            .SingleOrDefaultAsync(
                x =>
                    x.Course.Code == AcademicSeedData.CourseCode1
                    && x.Term.TermType == Domain.Modules.Academic.TermType.Fall
                    && x.Term.AcademicYear.Name == AcademicSeedData.YearName,
                cancellationToken
            );
        if (offering is null)
            return;

        var sections = await context
            .Sections.Include(x => x.Staff)
            .Include(x => x.ScheduleSlots)
            .Where(x => x.CourseOfferingId == offering.Id)
            .ToListAsync(cancellationToken);

        foreach (var section in sections)
        {
            var primary = section.Staff.SingleOrDefault(x => x.IsPrimary);
            var slot = section.ScheduleSlots.FirstOrDefault();
            if (primary is null || slot is null)
                continue;

            var sessionExists = await context.ActualSectionSessions.AnyAsync(
                x =>
                    x.SectionId == section.Id
                    && x.WeekNumber == 1
                    && x.Status != SessionStatus.Cancelled,
                cancellationToken
            );

            ActualSectionSession? session;
            if (sessionExists)
            {
                session = await context
                    .ActualSectionSessions.Where(x =>
                        x.SectionId == section.Id && x.WeekNumber == 1
                    )
                    .OrderBy(x => x.Date)
                    .FirstAsync(cancellationToken);
            }
            else
            {
                session = new ActualSectionSession
                {
                    SectionId = section.Id,
                    WeekNumber = 1,
                    VenueId = slot.VenueId,
                    Date = new DateOnly(2026, 10, 3).AddDays(sections.IndexOf(section)),
                    StartTime = slot.StartTime,
                    EndTime = slot.EndTime,
                    OriginalTA_Id = primary.TA_UserId,
                    EffectiveTA_Id = primary.TA_UserId,
                    Status = SessionStatus.Scheduled,
                    ChangeReason = null,
                };
                await context.ActualSectionSessions.AddAsync(session, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
            }

            var studentIds = await context
                .SectionEnrollments.Where(x => x.SectionId == section.Id)
                .Select(x => x.StudentId)
                .ToListAsync(cancellationToken);

            var existingIds = await context
                .AttendanceRecords.Where(x => x.ActualSectionSessionId == session.Id)
                .Select(x => x.StudentId)
                .ToListAsync(cancellationToken);

            foreach (var studentId in studentIds.Except(existingIds))
            {
                await context.AttendanceRecords.AddAsync(
                    new AttendanceRecord
                    {
                        ActualSectionSessionId = session.Id,
                        StudentId = studentId,
                        Status = AttendanceStatus.Present,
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
