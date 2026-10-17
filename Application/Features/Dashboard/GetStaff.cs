using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Dashboard;

/// <summary>
/// Staff action cards (professors + TAs), scoped to teaching sections only:
/// 1) sessions of the current (per-section) week with no attendance marked yet,
/// 2) absences of the last session that has records,
/// 3) enrolled students whose attendance rate is below the threshold.
/// Unread notifications intentionally live in the navbar bell only.
/// </summary>
public sealed class GetStaff(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStaff.Query, GetStaff.Response>
{
    /// <summary>الحد الأدنى لنسبة الحضور قبل اعتبار الطالب تحت الخطر.</summary>
    private const int RiskThresholdPercent = 75;

    public sealed record Query() : IResultRequest<Response>;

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

        var sectionQuery = context.Sections.AsQueryable();
        if (scope is not null)
            sectionQuery = sectionQuery.Where(x => scope.Contains(x.Id));

        var sections = await sectionQuery
            .Select(x => new
            {
                x.Id,
                x.CourseOffering.Course.Code,
                x.SectionNumber,
                TermStart = x.CourseOffering.Term.StartDate,
            })
            .ToListAsync(ct);

        if (sections.Count == 0)
            return new Response(0, null, null, 0);

        var sectionIds = sections.Select(x => x.Id).ToList();
        var termStart = sections.ToDictionary(x => x.Id, x => x.TermStart);
        var today = DateOnly.FromDateTime(DateTime.Today);

        var sessions = await context
            .ActualSectionSessions.Where(s =>
                sectionIds.Contains(s.SectionId) && s.Status != SessionStatus.Cancelled
            )
            .Select(s => new
            {
                s.Id,
                s.SectionId,
                s.WeekNumber,
                s.Date,
                s.StartTime,
                Marked = context.AttendanceRecords.Any(r => r.ActualSectionSessionId == s.Id),
                Absent = context.AttendanceRecords.Count(r =>
                    r.ActualSectionSessionId == s.Id && r.Status == AttendanceStatus.Absent
                ),
            })
            .ToListAsync(ct);

        // 1) جلسات الأسبوع الجاري (لكل سكشن أسبوعه المشتق من بداية ترمه) بدون تحضير.
        var pending = sessions
            .Where(s => !s.Marked && s.WeekNumber == ResolveWeek(today, termStart[s.SectionId]))
            .OrderBy(s => s.Date)
            .ThenBy(s => s.StartTime)
            .ToList();
        var firstPending = pending.FirstOrDefault();

        // 2) آخر جلسة أتحضرت فعلاً + عدد غيابها (الجلسات غير المحضَّرة مستثناة).
        var lastMarked = sessions
            .Where(s => s.Marked)
            .OrderByDescending(s => s.Date)
            .ThenByDescending(s => s.StartTime)
            .FirstOrDefault();
        var lastSession = lastMarked is null
            ? null
            : sections.ToLookup(x => x.Id)[lastMarked.SectionId]
                .Select(x => new LastSessionDto(
                    x.Code,
                    x.SectionNumber,
                    lastMarked.Date,
                    lastMarked.Absent
                ))
                .First();

        // 3) الطلبة المسكنون في سكاشني اللي نسبة حضورهم أقل من الحد (المتأخر والمستأذن يُحسبان حضوراً).
        var enrolledIds = (
            await context
                .SectionEnrollments.Where(e => sectionIds.Contains(e.SectionId))
                .Select(e => e.StudentId)
                .ToListAsync(ct)
        ).ToHashSet();

        var perStudent = await context
            .AttendanceRecords.Where(r => !r.IsGuest && sectionIds.Contains(r.Session.SectionId))
            .GroupBy(r => r.StudentId)
            .Select(g => new
            {
                StudentId = g.Key,
                Total = g.Count(),
                Attended = g.Count(x => x.Status != AttendanceStatus.Absent),
            })
            .ToListAsync(ct);

        var riskCount = perStudent.Count(s =>
            enrolledIds.Contains(s.StudentId)
            && s.Total > 0
            && 100.0 * s.Attended / s.Total < RiskThresholdPercent
        );

        return new Response(
            pending.Count,
            firstPending?.Id,
            lastSession,
            riskCount
        );
    }

    /// <summary>رقم الأسبوع الأكاديمي = الأسابيع المنقضية من بداية الترم (أقل حداً 1).</summary>
    private static int ResolveWeek(DateOnly date, DateTimeOffset termStart)
    {
        var days = (date.ToDateTime(TimeOnly.MinValue) - termStart.Date).TotalDays;
        var week = (int)Math.Floor(days / 7) + 1;
        return Math.Max(week, 1);
    }
}
