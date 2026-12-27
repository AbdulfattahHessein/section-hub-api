using Application.Authentication;
using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Watch;

/// <summary>
/// The student's own absence standing, one row per section they sit in.
/// </summary>
/// <remarks>
/// The dashboard banner and the section page read this: a student is warned where the absence
/// is, and a section they are fine in never shows a warning borrowed from another course.
/// The level comes from the stored thresholds, so the banner, the notification and the staff
/// list cannot disagree.
/// </remarks>
public sealed class GetStudentWatch(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settingsStore
) : IResultRequestHandler<GetStudentWatch.Query, GetStudentWatch.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record SectionAbsence
    {
        public required Guid SectionId { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required string SectionNumber { get; init; }
        public int Marked { get; init; }
        public int Absent { get; init; }
        public int Rate { get; init; }

        /// <summary>The term's teaching weeks — the denominator the rate and the banner are measured against.</summary>
        public int TeachingWeeks { get; init; }
        public int AbsencePercent { get; init; }

        /// <summary>none | warning | denial — the UI decides the words and the colour.</summary>
        public required string Level { get; init; }
    }

    public sealed record Response(
        List<SectionAbsence> Sections,
        int WarningPercent,
        int DenialPercent
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;
        var settings = await settingsStore.GetAsync(ct);

        var enrolled = await context
            .SectionEnrollments.AsNoTracking()
            .Where(e => e.StudentId == me)
            .Select(e => new
            {
                e.SectionId,
                e.Section.SectionNumber,
                CourseCode = e.Section.CourseOffering.Course.Code,
                CourseTitle = e.Section.CourseOffering.Course.Title,
            })
            .ToListAsync(ct);

        // A guest row counts for the section the student actually belongs to, the same
        // attribution the dashboard and the profile already use.
        var marks = await context
            .AttendanceRecords.AsNoTracking()
            .Countable()
            .Where(r => r.StudentId == me)
            .Select(r => new { SectionId = r.HomeSectionId ?? r.Session.SectionId, r.Status })
            .ToListAsync(ct);

        var bySection = marks
            .GroupBy(m => m.SectionId)
            .ToDictionary(
                g => g.Key,
                g => (
                    Marked: g.Count(),
                    Absent: g.Count(x => x.Status == AttendanceStatus.Absent),
                    Attended: g.Count(x => x.Status != AttendanceStatus.Absent)
                )
            );

        var rows = new List<SectionAbsence>(enrolled.Count);
        foreach (var section in enrolled)
        {
            bySection.TryGetValue(section.SectionId, out var stat);
            var teachingWeeks = await context.ForSectionsAsync([section.SectionId], ct);
            var percent = TermWeeks.AbsencePercent(stat.Absent, teachingWeeks, stat.Marked);

            rows.Add(
                new SectionAbsence
                {
                    SectionId = section.SectionId,
                    CourseCode = section.CourseCode,
                    CourseTitle = section.CourseTitle,
                    SectionNumber = section.SectionNumber,
                    Marked = stat.Marked,
                    Absent = stat.Absent,
                    Rate = AttendancePolicy.AttendancePercent(stat.Attended, stat.Marked),
                    TeachingWeeks = teachingWeeks,
                    AbsencePercent = percent,
                    Level = LevelOf(percent, settings),
                }
            );
        }

        return new Response(
            rows.OrderByDescending(x => x.AbsencePercent).ThenBy(x => x.CourseCode).ToList(),
            settings.WarningAbsencePercent,
            settings.DenialAbsencePercent
        );
    }

    /// <summary>One definition of the level, shared with the staff list.</summary>
    internal static string LevelOf(int absencePercent, AttendanceSettings settings) =>
        absencePercent >= settings.DenialAbsencePercent
            ? "denial"
            : absencePercent >= settings.WarningAbsencePercent
                ? "warning"
                : "none";
}
