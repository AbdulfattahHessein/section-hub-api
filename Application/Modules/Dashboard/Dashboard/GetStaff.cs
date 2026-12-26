using Application.Authentication;
using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Dashboard.Dashboard;

/// <summary>
/// Staff action cards (professors + TAs), scoped to teaching sections only:
/// 1) sessions of the current (per-section) week with no attendance marked yet,
/// 2) absences of the last session that has records,
/// 3) enrolled students whose attendance rate is below the threshold.
/// Unread notifications intentionally live in the navbar bell only.
/// </summary>
public sealed class GetStaff(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settingsStore
) : IResultRequestHandler<GetStaff.Query, GetStaff.Response>
{
    public sealed record Query(DateOnly? Date = null) : IResultRequest<Response>;

    public sealed record Response(
        int PendingAttendanceCount,
        Guid? PendingAttendanceSessionId,
        LastSessionDto? LastSession,
        int RiskStudentsCount
    );

    public sealed record LastSessionDto(
        string CourseCode,
        string SectionNumber,
        DateOnly Date,
        int AbsentCount
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        // Null = unrestricted (admin).
        var scope = context.TeachingSectionIds(userContext);

        var sectionQuery = context.Sections.AsNoTracking().AsQueryable();
        if (scope is not null)
            sectionQuery = sectionQuery.Where(x => scope.Contains(x.Id));

        var sections = await sectionQuery
            .Select(x => new
            {
                x.Id,
                x.CourseOffering.Course.Code,
                x.SectionNumber,
                TermStart = x.CourseOffering.Term.StartDate,
                TermEnd = x.CourseOffering.Term.EndDate,
            })
            .ToListAsync(ct);

        if (sections.Count == 0)
            return new Response(0, null, null, 0);

        var sectionIds = sections.Select(x => x.Id).ToList();
        var today = query.Date ?? DateOnly.FromDateTime(DateTime.Today);

        // Current academic week per section, resolved once and reused below.
        var weekBySection = sections.ToDictionary(
            x => x.Id,
            x => AcademicWeekResolver.Resolve(today, x.TermStart)
        );
        // Distinct weeks (sections can span terms) — keeps the SQL below bounded.
        var weeks = weekBySection.Values.Distinct().ToList();

        // 1) Current-week sessions with no attendance marked — the week filter is
        //    pushed into SQL; per-section refinement happens in memory.
        var sessions = await context
            .ActualSectionSessions.AsNoTracking()
            .Where(s =>
                sectionIds.Contains(s.SectionId)
                && s.Status != SessionStatus.Cancelled
                && weeks.Contains(s.WeekNumber)
            )
            .Select(s => new
            {
                s.Id,
                s.SectionId,
                s.WeekNumber,
                s.Date,
                s.StartTime,
                // No per-session absence count here: only the Marked flag is read
                // below, and the last-marked query computes its own count for the
                // single row it returns. Counting absences for every session in
                // the week was a correlated COUNT the result never used.
                Marked = context.AttendanceRecords.Any(r => r.ActualSectionSessionId == s.Id),
            })
            .ToListAsync(ct);

        var pending = sessions
            .Where(s => !s.Marked && s.WeekNumber == weekBySection.GetValueOrDefault(s.SectionId))
            .OrderBy(s => s.Date)
            .ThenBy(s => s.StartTime)
            .ToList();
        var firstPending = pending.FirstOrDefault();

        // 2) Last actually-marked session — the whole ORDER BY/TOP 1 and its
        //    absence count run on the database, only comparable rows are touched.
        // A handful of the newest marked sessions, newest first: the card must point at a
        // session that still counts, so a marked session dated outside the term is skipped
        // rather than shown as "the last session attended".
        var markedCandidates = await context
            .ActualSectionSessions.AsNoTracking()
            .Where(s =>
                sectionIds.Contains(s.SectionId)
                && s.Status != SessionStatus.Cancelled
                && context.AttendanceRecords.Any(r => r.ActualSectionSessionId == s.Id)
            )
            .OrderByDescending(s => s.Date)
            .ThenByDescending(s => s.StartTime)
            .Take(20)
            .Select(s => new
            {
                s.SectionId,
                s.Date,
                Absent = context.AttendanceRecords.Count(r =>
                    r.ActualSectionSessionId == s.Id && r.Status == AttendanceStatus.Absent
                ),
            })
            .ToListAsync(ct);

        var termsById = sections.ToDictionary(x => x.Id, x => (x.TermStart, x.TermEnd));
        var lastMarked = markedCandidates.FirstOrDefault(c =>
            termsById.TryGetValue(c.SectionId, out var term)
            && c.Date.ToDateTime(TimeOnly.MinValue) >= term.TermStart.Date
            && c.Date.ToDateTime(TimeOnly.MinValue) <= term.TermEnd.Date
        );

        var lastMarkedSection = lastMarked is null
            ? null
            : sections.FirstOrDefault(x => x.Id == lastMarked.SectionId);
        var lastSession =
            lastMarkedSection is null || lastMarked is null
                ? null
                : new LastSessionDto(
                    lastMarkedSection.Code,
                    lastMarkedSection.SectionNumber,
                    lastMarked.Date,
                    lastMarked.Absent
                );

        // 3) Enrolled students in my sections below the threshold — one server-side
        //    aggregate; the enrollment filter is an EXISTS, no lists are materialized
        //    (late and excused count as attended).
        var riskPercent = (await settingsStore.GetAsync(ct)).RiskAttendancePercent;

        var riskCount = await context
            .AttendanceRecords.AsNoTracking()
            .Countable()
            .Where(r =>
                sectionIds.Contains(r.Session.SectionId)
                || (r.HomeSectionId != null && sectionIds.Contains(r.HomeSectionId.Value))
            )
            .GroupBy(r => r.StudentId)
            .Select(g => new
            {
                StudentId = g.Key,
                Total = g.Count(),
                Attended = g.Count(x => x.Status != AttendanceStatus.Absent),
            })
            .Where(s =>
                s.Total > 0
                && 100.0 * s.Attended / s.Total < riskPercent
                && context.SectionEnrollments.Any(e =>
                    sectionIds.Contains(e.SectionId) && e.StudentId == s.StudentId
                )
            )
            .CountAsync(ct);

        return new Response(pending.Count, firstPending?.Id, lastSession, riskCount);
    }
}
