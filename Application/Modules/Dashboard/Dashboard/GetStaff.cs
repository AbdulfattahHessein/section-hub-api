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
        DateOnly? PendingAttendanceSessionDate,
        string? PendingAttendanceSessionLabel,
        LastSessionDto? LastSession,
        int RiskStudentsCount,
        // The queue itself, oldest first, so the card can show what the number counts instead
        // of sending the reader to one session and leaving the rest unnamed.
        List<PendingSessionDto> PendingAttendanceSessions,
        // How many sections this account teaches, read from the same scope every other number
        // in this response is computed from. The staff home shows one empty state when it is
        // zero, instead of four separate "nothing here" cards.
        int SectionsCount
    );

    public sealed record PendingSessionDto(
        Guid Id,
        DateOnly Date,
        string Label,
        string CourseTitle
    );

    public sealed record LastSessionDto(
        string CourseTitle,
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
                Title = x.CourseOffering.Course.Title,
                x.SectionNumber,
                TermStart = x.CourseOffering.Term.StartDate,
                TermEnd = x.CourseOffering.Term.EndDate,
            })
            .ToListAsync(ct);

        if (sections.Count == 0)
            return new Response(0, null, null, null, null, 0, [], 0);

        var sectionIds = sections.Select(x => x.Id).ToList();
        // The faculty's date, not the host's: on a UTC host, "today" is still yesterday until
        // 02:00 in Cairo, and a sheet that went unapproved last night did not appear as waiting.
        var today = query.Date ?? FacultyClock.Today(DateTimeOffset.UtcNow);

        // 1) Sessions whose date has passed and whose sheet is still open — the queue the TA
        //    has to clear. Approval stays a manual click on purpose (a signed-off sheet freezes
        //    the numbers grades are computed from), so the app's job is to count them and put
        //    the oldest one in front of whoever can approve it.
        //    Compared by date, like the session chips: a session dated today is not late until
        //    tomorrow, so the counter and the label never disagree about the same row.
        var pending = await context
            .ActualSectionSessions.AsNoTracking()
            .Where(s =>
                sectionIds.Contains(s.SectionId)
                && s.Status != SessionStatus.Cancelled
                && s.AttendanceClosedAt == null
                && s.Date < today
            )
            .OrderBy(s => s.Date)
            .ThenBy(s => s.StartTime)
            .Select(s => new
            {
                s.Id,
                s.Date,
                Code = s.Section.CourseOffering.Course.Code,
                Title = s.Section.CourseOffering.Course.Title,
                s.Section.SectionNumber,
            })
            .ToListAsync(ct);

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
                    lastMarkedSection.Title,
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

        return new Response(
            pending.Count,
            firstPending?.Id,
            firstPending?.Date,
            firstPending is null ? null : $"{firstPending.Code} — {firstPending.SectionNumber}",
            lastSession,
            riskCount,
            // Five: the number the cards draw. It used to be six here and five on the admin
            // card, so the same queue looked different on two screens.
            pending
                .Take(5)
                .Select(x => new PendingSessionDto(
                    x.Id,
                    x.Date,
                    $"{x.Code} — {x.SectionNumber}",
                    x.Title
                ))
                .ToList(),
            sections.Count
        );
    }
}
