using Application.Authentication;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Students.StudentProfiles;

/// <summary>
/// Student hero summary: profile, attendance stats and sections (with TA and rates).
/// </summary>
public sealed class GetSummary(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetSummary.Query, GetSummary.Response>
{
    public sealed record Query(Guid StudentId, Guid? TermId) : IResultRequest<Response>;

    public sealed record SectionDto(
        Guid SectionId,
        string SectionNumber,
        string CourseCode,
        string CourseTitle,
        string? TaName,
        int Marked,
        int Present,
        int Absent,
        int Late,
        int Excused,
        int Rate,
        int TotalSessions,
        int Unmarked
    );

    public sealed record StatsDto(
        int Marked,
        int Present,
        int Absent,
        int Late,
        int Excused,
        int Rate,
        int TotalSessions,
        int Unmarked
    );

    public sealed record Response(
        StudentInfo Student,
        StatsDto Stats,
        IReadOnlyList<SectionDto> Sections
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var scope = await StudentProfileScope.ResolveAsync(
            context,
            userContext,
            query.StudentId,
            query.TermId,
            ct
        );
        if (scope.IsFailed)
            return scope.Error;
        var (student, visible) = scope.Value;

        var sectionIds = visible.Select(e => e.SectionId).ToList();

        var counts = await context
            .AttendanceRecords.Countable()
            .Where(r =>
                r.StudentId == query.StudentId
                && (
                    sectionIds.Contains(r.Session.SectionId)
                    || (r.HomeSectionId != null && sectionIds.Contains(r.HomeSectionId.Value))
                )
            )
            .GroupBy(r => new
            {
                SectionId = r.IsGuest
                    ? (r.HomeSectionId ?? r.Session.SectionId)
                    : r.Session.SectionId,
                r.Status,
            })
            .Select(g => new
            {
                g.Key.SectionId,
                g.Key.Status,
                Count = g.Count(),
            })
            .ToListAsync(ct);

        int Count(Guid sectionId, AttendanceStatus status) =>
            counts.Where(x => x.SectionId == sectionId && x.Status == status).Sum(x => x.Count);

        var primaryTas = await context
            .SectionStaff.Where(s => sectionIds.Contains(s.SectionId) && s.IsPrimary)
            .Select(s => new { s.SectionId, s.TA.Name })
            .ToListAsync(ct);
        var taBySection = primaryTas.ToDictionary(x => x.SectionId, x => x.Name);

        var sessionCounts = await context
            .ActualSectionSessions.Where(s =>
                sectionIds.Contains(s.SectionId) && s.Status != SessionStatus.Cancelled
            )
            .GroupBy(s => s.SectionId)
            .Select(g => new { SectionId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var totalBySection = sessionCounts.ToDictionary(x => x.SectionId, x => x.Count);

        var sections = visible
            .OrderBy(s => s.CourseCode)
            .ThenBy(s => s.SectionNumber)
            .Select(v =>
            {
                var present = Count(v.SectionId, AttendanceStatus.Present);
                var absent = Count(v.SectionId, AttendanceStatus.Absent);
                var late = Count(v.SectionId, AttendanceStatus.Late);
                var excused = Count(v.SectionId, AttendanceStatus.Excused);
                var marked = present + absent + late + excused;
                var total = totalBySection.GetValueOrDefault(v.SectionId);
                return new SectionDto(
                    v.SectionId,
                    v.SectionNumber,
                    v.CourseCode,
                    v.CourseTitle,
                    taBySection.GetValueOrDefault(v.SectionId),
                    marked,
                    present,
                    absent,
                    late,
                    excused,
                    AttendancePolicy.AttendancePercent(present + late + excused, marked),
                    total,
                    Math.Max(0, total - marked)
                );
            })
            .ToList();

        // Late and excused count as attended.
        var attended = sections.Sum(s => s.Present + s.Late + s.Excused);
        var markedTotal = sections.Sum(s => s.Marked);
        var totalSessions = sections.Sum(s => s.TotalSessions);

        var stats = new StatsDto(
            markedTotal,
            sections.Sum(s => s.Present),
            sections.Sum(s => s.Absent),
            sections.Sum(s => s.Late),
            sections.Sum(s => s.Excused),
            AttendancePolicy.AttendancePercent(attended, markedTotal),
            totalSessions,
            Math.Max(0, totalSessions - markedTotal)
        );

        return new Response(student, stats, sections);
    }
}
