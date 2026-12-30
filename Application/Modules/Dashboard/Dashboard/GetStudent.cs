using Application.Authentication;
using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Dashboard.Dashboard;

/// <summary>
/// Student home (strictly own data): enrolled sections + their attendance
/// summary — the dashboard cards' source. Unread notifications live in the
/// navbar bell only; the agenda lives in /dashboard/student/agenda.
/// Cancelled sessions don't count toward totals; late & excused count as
/// attended (same convention as student profiles summary).
/// </summary>
public sealed class GetStudent(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settingsStore
) : IResultRequestHandler<GetStudent.Query, GetStudent.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record EnrolledSectionDto(
        Guid SectionId,
        string SectionNumber,
        string CourseCode,
        string CourseTitle
    );

    public sealed record AttendanceDto(
        int Marked,
        int Present,
        int Absent,
        int Late,
        int Excused,
        int Rate,
        int TotalSessions,
        int Unmarked,
        int AbsencePercent,
        string AbsenceLevel,
        /// <summary>The term's teaching weeks — the denominator behind the percentage.</summary>
        int TeachingWeeks
    );

    /// <summary>The last few graded items, so the home screen can show a score without a click.</summary>
    public sealed record LatestGradeDto(
        Guid AssessmentItemId,
        string Title,
        string CourseCode,
        string CourseTitle,
        decimal? Score,
        decimal MaxScore,
        DateTimeOffset? At
    );

    public sealed record Response(
        int EnrolledSectionsCount,
        AttendanceDto Attendance,
        List<EnrolledSectionDto> MySections,
        List<LatestGradeDto> LatestGrades
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;

        var enrollments = await context
            .SectionEnrollments.Where(e => e.StudentId == me)
            .Select(e => new
            {
                e.SectionId,
                e.Section.SectionNumber,
                Code = e.Section.CourseOffering.Course.Code,
                Title = e.Section.CourseOffering.Course.Title,
            })
            .ToListAsync(ct);

        var sectionIds = enrollments.Select(x => x.SectionId).ToList();

        // My sections' sessions excluding cancelled.
        var totalSessions = await context
            .ActualSectionSessions.Where(s =>
                sectionIds.Contains(s.SectionId) && s.Status != SessionStatus.Cancelled
            )
            .CountAsync(ct);

        var counts = await context
            .AttendanceRecords.Countable()
            .Where(r =>
                r.StudentId == me
                && (
                    sectionIds.Contains(r.Session.SectionId)
                    || (r.HomeSectionId != null && sectionIds.Contains(r.HomeSectionId.Value))
                )
            )
            .GroupBy(r => r.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct);

        int Count(AttendanceStatus status) => counts.Where(x => x.Key == status).Sum(x => x.Count);

        var present = Count(AttendanceStatus.Present);
        var absent = Count(AttendanceStatus.Absent);
        var late = Count(AttendanceStatus.Late);
        var excused = Count(AttendanceStatus.Excused);
        // Late and excused count as attended.
        var marked = present + absent + late + excused;
        var attended = present + late + excused;
        var rate = AttendancePolicy.AttendancePercent(attended, marked);

        // The same numbers the warning notifications use, so the banner and the
        // notification cannot disagree: none -> warning -> denial.
        var settings = await settingsStore.GetAsync(ct);
        // Absence is measured against the term's teaching weeks, not the sessions
        // held so far: one absence in a 13-week term is 8%, not 33% after three weeks.
        var teachingWeeks = await context.ForSectionsAsync(sectionIds, ct);
        // Absence is a per-section figure and cannot be summed: 18 absences across six sections
        // against one term's 13 weeks reads 100%, which is why this used to answer denial next to
        // 18 absences out of 72 marks. The card shows the section the student is worst in, which
        // is the one a warning would name.
        var perSection = await context
            .AttendanceRecords.Countable()
            .Where(r =>
                r.StudentId == me
                && (
                    sectionIds.Contains(r.Session.SectionId)
                    || (r.HomeSectionId != null && sectionIds.Contains(r.HomeSectionId.Value))
                )
            )
            .GroupBy(r => r.HomeSectionId ?? r.Session.SectionId)
            .Select(g => new
            {
                Absent = g.Count(x => x.Status == AttendanceStatus.Absent),
                Marked = g.Count(),
            })
            .ToListAsync(ct);
        var absencePercent = perSection.Count == 0
            ? 0
            : perSection.Max(x => TermWeeks.AbsencePercent(x.Absent, teachingWeeks, x.Marked));
        var absenceLevel =
            absencePercent >= settings.DenialAbsencePercent
                ? "denial"
                : absencePercent >= settings.WarningAbsencePercent
                    ? "warning"
                    : "none";

        // The newest graded items: the dashboard shows the last score, not a link to find it.
        var latestGrades = await context
            .StudentGradeRecords.AsNoTracking()
            .Where(r => r.StudentId == me && r.Score != null)
            .OrderByDescending(r => r.UpdatedAt ?? r.CreatedAt)
            .Take(3)
            .Select(r => new LatestGradeDto(
                r.AssessmentItemId,
                r.AssessmentItem.Title,
                r.AssessmentItem.CourseOffering.Course.Code,
                r.AssessmentItem.CourseOffering.Course.Title,
                r.Score,
                r.AssessmentItem.MaxScore,
                r.UpdatedAt ?? r.CreatedAt
            ))
            .ToListAsync(ct);

        return new Response(
            enrollments.Count,
            new AttendanceDto(
                marked,
                present,
                absent,
                late,
                excused,
                rate,
                totalSessions,
                Math.Max(0, totalSessions - marked),
                absencePercent,
                absenceLevel,
                teachingWeeks
            ),
            enrollments
                .Select(e => new EnrolledSectionDto(e.SectionId, e.SectionNumber, e.Code, e.Title))
                .OrderBy(s => s.CourseCode)
                .ToList(),
            latestGrades
        );
    }
}
