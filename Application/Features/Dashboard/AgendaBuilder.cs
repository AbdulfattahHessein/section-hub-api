using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Dashboard;

/// <summary>
/// Shared agenda assembly: weekly slots of a section scope on a given date,
/// matched against actual sessions (exact date first, then same week).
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
        int WeekNumber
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
            })
            .ToListAsync(ct);

        var sectionIds = rows.Select(r => r.SectionId).Distinct().ToList();

        // جلسات سكاشن الscope بدون الملغاة — بالمطابقة بالتاريخ أو بنفس الأسبوع.
        var sessions = await context
            .ActualSectionSessions.Where(s =>
                sectionIds.Contains(s.SectionId) && s.Status != SessionStatus.Cancelled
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
                s.WeekNumber
            ))
            .ToListAsync(ct);

        var sessionsBySection = sessions
            .GroupBy(s => s.SectionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // سجل حضور قائليه الخاص على الجلسات المطابقة — للطالب فقط.
        Dictionary<Guid, AttendanceStatus> recordBySession = new();
        if (meStudentId is not null && sessions.Count > 0)
        {
            var sessionIds = sessions.Select(s => s.Id).ToList();
            var myRecords = await context
                .AttendanceRecords.Where(r =>
                    r.StudentId == meStudentId
                    && sessionIds.Contains(r.ActualSectionSessionId)
                )
                .Select(r => new { r.ActualSectionSessionId, r.Status })
                .ToListAsync(ct);
            recordBySession = myRecords.ToDictionary(
                r => r.ActualSectionSessionId,
                r => r.Status
            );
        }

        var result = new List<Row>(rows.Count);
        var claimed = new HashSet<Guid>();

        foreach (var r in rows)
        {
            var week = ResolveWeek(date, r.TermStart);
            var mySessions = sessionsBySection.GetValueOrDefault(r.SectionId) ?? [];

            // 1) جلسة بتاريخ اليوم ده بالظبط.
            // 2) غير كده: جلسة نفس الأسبوع (مثلاً اتعملت من يوم تاني).
            var session =
                mySessions.FirstOrDefault(s => s.Date == date)
                ?? mySessions
                    .Where(s => s.WeekNumber == week && !claimed.Contains(s.Id))
                    .OrderBy(s => s.Status)
                    .FirstOrDefault();

            if (session is not null)
            {
                // سكشن قد يكون له ميعادان في نفس اليوم، والجلسة الواحدة أسبوعياً.
                claimed.Add(session.Id);
            }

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
                    session,
                    session is null ? null : recordBySession.GetValueOrDefault(session.Id)
                )
            );
        }

        return result;
    }

    /// <summary>رقم الأسبوع الأكاديمي = الأسابيع المنقضية من بداية الترم (أقل حداً 1).</summary>
    private static int ResolveWeek(DateOnly date, DateTimeOffset termStart)
    {
        var days = (date.ToDateTime(TimeOnly.MinValue) - termStart.Date).TotalDays;
        var week = (int)Math.Floor(days / 7) + 1;
        return Math.Max(week, 1);
    }
}
