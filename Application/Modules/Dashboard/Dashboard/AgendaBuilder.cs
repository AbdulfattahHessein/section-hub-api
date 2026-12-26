using Application.Common.Academic;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Dashboard.Dashboard;

/// <summary>
/// Shared agenda assembly: weekly slots of a section scope on a given date,
/// matched against actual sessions (exact date first, then same week).
/// Cancelled sessions stay in the result so the row can say the meeting was
/// called off; the caller decides how to draw that.
/// When <paramref name="meStudentId"/> is provided (student agenda) each row
/// also carries the caller's own attendance status on the matched session.
/// </summary>
public static class AgendaBuilder
{
    public sealed record SessionDto(
        Guid Id,
        Guid SectionId,
        SessionStatus Status,
        Guid VenueId,
        string VenueName,
        TimeOnly StartTime,
        TimeOnly EndTime,
        DateOnly Date,
        int WeekNumber,
        string? ChangeReason
    );

    public sealed record Row(
        Guid SectionId,
        Guid CourseOfferingId,
        Guid TermId,
        string CourseCode,
        string CourseTitle,
        string SectionNumber,
        DayOfWeek DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime,
        Guid VenueId,
        string VenueName,
        int WeekNumber,
        bool OutsideTerm,
        SessionDto? Session,
        AttendanceStatus? AttendanceStatus
    );

    public static async Task<List<Row>> BuildAsync(
        IAppDbContext context,
        IQueryable<Guid>? scope,
        DateOnly date,
        Guid? meStudentId,
        CancellationToken ct = default
    )
    {
        var day = date.DayOfWeek;

        var slots = context.SectionScheduleSlots.Where(sl => sl.DayOfWeek == day);
        if (scope is not null)
            slots = slots.Where(sl => scope.Contains(sl.SectionId));

        var rows = await slots
            .AsNoTracking()
            .OrderBy(sl => sl.StartTime)
            .Select(sl => new
            {
                SectionId = sl.SectionId,
                CourseOfferingId = sl.Section.CourseOfferingId,
                CourseCode = sl.Section.CourseOffering.Course.Code,
                CourseTitle = sl.Section.CourseOffering.Course.Title,
                sl.Section.SectionNumber,
                sl.DayOfWeek,
                sl.StartTime,
                sl.EndTime,
                VenueId = sl.VenueId,
                VenueName = sl.Venue.Name,
                TermId = sl.Section.CourseOffering.TermId,
                TermStart = sl.Section.CourseOffering.Term.StartDate,
                TermEnd = sl.Section.CourseOffering.Term.EndDate,
            })
            .ToListAsync(ct);

        var sectionIds = rows.Select(r => r.SectionId).Distinct().ToList();

        // The week each section resolves to for this date (sections can span terms).
        var weeks = rows.Select(r => AcademicWeekResolver.Resolve(date, r.TermStart))
            .Distinct()
            .ToList();

        // Bounded fetch: exact-date matches plus only the sessions of the target weeks —
        // never the whole term. Section-scope, cancelled sessions included so the day can
        // say a meeting was called off instead of looking empty; matched by exact date
        // first, then same week.
        var sessions = await context
            .ActualSectionSessions.AsNoTracking()
            .Where(s =>
                sectionIds.Contains(s.SectionId) && (s.Date == date || weeks.Contains(s.WeekNumber))
            )
            .Select(s => new SessionDto(
                s.Id,
                s.SectionId,
                s.Status,
                s.VenueId,
                s.Venue.Name,
                s.StartTime,
                s.EndTime,
                s.Date,
                s.WeekNumber,
                s.ChangeReason
            ))
            .ToListAsync(ct);

        var sessionsBySection = sessions
            .GroupBy(s => s.SectionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // The caller's own attendance record on matched sessions — students only.
        Dictionary<Guid, AttendanceStatus> recordBySession = new();
        if (meStudentId is not null && sessions.Count > 0)
        {
            var sessionIds = sessions.Select(s => s.Id).ToList();
            var myRecords = await context
                .AttendanceRecords.AsNoTracking()
                .Where(r =>
                    r.StudentId == meStudentId && sessionIds.Contains(r.ActualSectionSessionId)
                )
                .Select(r => new { r.ActualSectionSessionId, r.Status })
                .ToListAsync(ct);
            recordBySession = myRecords.ToDictionary(r => r.ActualSectionSessionId, r => r.Status);
        }

        var result = new List<Row>(rows.Count);
        var claimed = new HashSet<Guid>();

        foreach (var r in rows)
        {
            var week = AcademicWeekResolver.Resolve(date, r.TermStart);
            var outsideTerm = AcademicWeekResolver.IsOutsideTerm(date, r.TermStart, r.TermEnd);
            var mySessions = sessionsBySection.GetValueOrDefault(r.SectionId) ?? [];

            // 1) A session on exactly this date.
            // 2) Otherwise: the same week's session (e.g. created on another day).
            // Status breaks ties so a live session wins over a cancelled one.
            var session =
                mySessions
                    .Where(s => s.Date == date)
                    .OrderBy(s => s.Status)
                    .FirstOrDefault()
                ?? mySessions
                    .Where(s => s.WeekNumber == week && !claimed.Contains(s.Id))
                    .OrderBy(s => s.Status)
                    .FirstOrDefault();

            if (session is not null)
            {
                // A section may have two slots on one day; there is one session per week.
                claimed.Add(session.Id);
            }

            // No record = no status. GetValueOrDefault would hand back 0, which the home page
            // would draw as an absence on every session nobody has marked yet.
            AttendanceStatus? marked =
                session is not null && recordBySession.TryGetValue(session.Id, out var status)
                    ? status
                    : null;

            result.Add(
                new Row(
                    r.SectionId,
                    r.CourseOfferingId,
                    r.TermId,
                    r.CourseCode,
                    r.CourseTitle,
                    r.SectionNumber,
                    r.DayOfWeek,
                    r.StartTime,
                    r.EndTime,
                    r.VenueId,
                    r.VenueName,
                    week,
                    outsideTerm,
                    session,
                    marked
                )
            );
        }

        return result;
    }
}
