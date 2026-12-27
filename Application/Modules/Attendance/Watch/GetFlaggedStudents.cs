using Application.Authentication;
using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Attendance;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Watch;

/// <summary>
/// The staff side of the absence line: who in my sections is at or past it.
/// </summary>
/// <remarks>
/// Scoped exactly like every other staff read — the sections the caller teaches, or everything
/// for an administrator — so a TA cannot see another section's students. The list is the
/// warning line, not the softer screening line the dashboard counter uses: these are the names
/// that need a conversation now.
/// </remarks>
public sealed class GetFlaggedStudents(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settingsStore
) : IResultRequestHandler<GetFlaggedStudents.Query, GetFlaggedStudents.Response>
{
    /// <param name="FacultyWide">Every section, for a reader who stands above the taught ones.</param>
    public sealed record Query(bool FacultyWide = false) : IResultRequest<Response>;

    public sealed record FlaggedStudent
    {
        public required Guid StudentId { get; init; }
        public required string Name { get; init; }
        public string? UniversityCode { get; init; }
        public required Guid SectionId { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required string SectionNumber { get; init; }
        public int Marked { get; init; }
        public int Absent { get; init; }
        /// <summary>Sessions held that this student attended — the other half of the fraction.</summary>
        public int Attended { get; init; }
        public int Rate { get; init; }
        /// <summary>The term's teaching weeks: the denominator the absence line is read against.</summary>
        public int TeachingWeeks { get; init; }
        public int AbsencePercent { get; init; }
        public required string Level { get; init; }
    }

    public sealed record Response(
        List<FlaggedStudent> Students,
        int WarningPercent,
        int DenialPercent
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var settings = await settingsStore.GetAsync(ct);

        // Null = unrestricted (admin).
        // A faculty-wide reader (an admin) teaches nothing, so the taught-sections scope would
        // hand them an empty page. The page can ask for every section instead, and only a reader
        // with that standing gets it.
        var scope = query.FacultyWide && userContext.IsAdmin
            ? null
            : context.TeachingSectionIds(userContext);

        var sectionQuery = context.Sections.AsNoTracking().AsQueryable();
        if (scope is not null)
            sectionQuery = sectionQuery.Where(x => scope.Contains(x.Id));

        var sections = await sectionQuery
            .Select(x => new
            {
                x.Id,
                x.SectionNumber,
                CourseCode = x.CourseOffering.Course.Code,
                CourseTitle = x.CourseOffering.Course.Title,
            })
            .ToListAsync(ct);

        if (sections.Count == 0)
            return new Response([], settings.WarningAbsencePercent, settings.DenialAbsencePercent);

        var sectionIds = sections.Select(x => x.Id).ToList();

        // One read of the marks for these sections, attributed the same way the student's own
        // watch attributes them: a guest row counts for the student's home section.
        var marks = await context
            .AttendanceRecords.AsNoTracking()
            .Countable()
            .Where(r =>
                sectionIds.Contains(r.Session.SectionId)
                || (r.HomeSectionId != null && sectionIds.Contains(r.HomeSectionId.Value))
            )
            .Select(r => new
            {
                r.StudentId,
                SectionId = r.HomeSectionId ?? r.Session.SectionId,
                r.Status,
            })
            .ToListAsync(ct);

        var byStudentSection = marks
            .GroupBy(m => new { m.StudentId, m.SectionId })
            .ToDictionary(
                g => g.Key,
                g => (
                    Marked: g.Count(),
                    Absent: g.Count(x => x.Status == AttendanceStatus.Absent),
                    Attended: g.Count(x => x.Status != AttendanceStatus.Absent)
                )
            );

        var roster = await context
            .SectionEnrollments.AsNoTracking()
            .Where(e => sectionIds.Contains(e.SectionId))
            .Select(e => new
            {
                e.SectionId,
                e.StudentId,
                e.Student.Name,
                e.Student.UniversityCode,
            })
            .ToListAsync(ct);

        var labels = sections.ToDictionary(x => x.Id);
        var rows = new List<FlaggedStudent>();

        foreach (var entry in roster)
        {
            var key = new { entry.StudentId, SectionId = entry.SectionId };
            if (!byStudentSection.TryGetValue(key, out var stat) || stat.Marked == 0)
                continue;

            var teachingWeeks = await context.ForSectionsAsync([entry.SectionId], ct);
            var percent = TermWeeks.AbsencePercent(stat.Absent, teachingWeeks, stat.Marked);
            var level = GetStudentWatch.LevelOf(percent, settings);
            if (level == "none")
                continue;

            var label = labels[entry.SectionId];
            rows.Add(
                new FlaggedStudent
                {
                    StudentId = entry.StudentId,
                    Name = entry.Name,
                    UniversityCode = entry.UniversityCode,
                    SectionId = entry.SectionId,
                    CourseCode = label.CourseCode,
                    CourseTitle = label.CourseTitle,
                    SectionNumber = label.SectionNumber,
                    Marked = stat.Marked,
                    Absent = stat.Absent,
                    Attended = stat.Attended,
                    Rate = AttendancePolicy.AttendancePercent(stat.Attended, stat.Marked),
                    TeachingWeeks = teachingWeeks,
                    AbsencePercent = percent,
                    Level = level,
                }
            );
        }

        return new Response(
            rows.OrderByDescending(x => x.AbsencePercent)
                .ThenByDescending(x => x.Level)
                .ThenBy(x => x.Name)
                .ToList(),
            settings.WarningAbsencePercent,
            settings.DenialAbsencePercent
        );
    }
}
