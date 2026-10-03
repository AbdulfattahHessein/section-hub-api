using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.StudentProfiles;

/// <summary>
/// ملف الطالب: بياناته وسكاشنه وجدوله القادم وسجل حضوره وإحصائياته.
/// الوصول حسب النطاق: الأدمن للكل، الليد لطرحه، المعيد لسكاشنه.
/// </summary>
public sealed class GetProfile(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetProfile.Query, GetProfile.Response>
{
    public sealed record Query(Guid StudentId) : IResultRequest<Response>;

    public sealed record StudentDto(Guid Id, string Name, string Email, string? UniversityCode, bool IsActive);

    public sealed record SectionDto(Guid SectionId, string SectionNumber, string CourseCode, string CourseTitle);

    public sealed record ScheduleDto(
        Guid SessionId,
        DateOnly Date,
        TimeOnly StartTime,
        TimeOnly EndTime,
        string VenueName,
        string CourseCode,
        string CourseTitle,
        string SectionNumber,
        string TaName,
        SessionStatus Status
    );

    public sealed record AttendanceDto(
        Guid SessionId,
        Guid SectionId,
        DateOnly Date,
        string CourseCode,
        string CourseTitle,
        string SectionNumber,
        AttendanceStatus Status,
        bool IsGuest,
        string? ExcusedReason
    );

    public sealed record SectionStatDto(
        Guid SectionId,
        string SectionNumber,
        string CourseCode,
        string CourseTitle,
        int Present,
        int Absent,
        int Late,
        int Excused,
        int Rate
    );

    public sealed record StatsDto(int Marked, int Present, int Absent, int Late, int Excused, int Rate);

    public sealed record Response(
        StudentDto Student,
        IReadOnlyList<SectionDto> Sections,
        IReadOnlyList<ScheduleDto> Schedule,
        IReadOnlyList<AttendanceDto> Attendance,
        StatsDto Stats,
        IReadOnlyList<SectionStatDto> BySection
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var student = await context
            .Users.Where(x => x.Id == query.StudentId)
            .Select(x => new StudentDto(x.Id, x.Name, x.Email, x.UniversityCode, x.IsActive))
            .SingleOrDefaultAsync(ct);

        if (student is null)
            return User.Errors.NotFound(query.StudentId);

        var enrollments = await context
            .SectionEnrollments.Where(e => e.StudentId == query.StudentId)
            .Select(e => new
            {
                e.SectionId,
                e.Section.SectionNumber,
                e.Section.CourseOffering.Course.Code,
                e.Section.CourseOffering.Course.Title,
                e.Section.CourseOffering.LeadInstructorId,
                StaffIds = e.Section.Staff.Select(s => s.TA_UserId).ToList(),
            })
            .ToListAsync(ct);

        var isAdmin = userContext.Roles.Contains(Role.Names.Admin);

        var visible = enrollments
            .Where(e =>
                isAdmin
                || (userContext.Roles.Contains(Role.Names.LeadInstructor)
                    && e.LeadInstructorId == userContext.UserId)
                || (userContext.Roles.Contains(Role.Names.TA)
                    && e.StaffIds.Contains(userContext.UserId))
            )
            .ToList();

        if (enrollments.Count > 0 && visible.Count == 0)
            return User.Errors.Forbidden();

        var sectionIds = visible.Select(e => e.SectionId).ToList();

        var sections = visible
            .Select(e => new SectionDto(e.SectionId, e.SectionNumber, e.Code, e.Title))
            .OrderBy(s => s.CourseCode)
            .ThenBy(s => s.SectionNumber)
            .ToList();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var schedule = await context
            .ActualSectionSessions.Where(s => sectionIds.Contains(s.SectionId) && s.Date >= today)
            .OrderBy(s => s.Date)
            .ThenBy(s => s.StartTime)
            .Select(s => new ScheduleDto(
                s.Id,
                s.Date,
                s.StartTime,
                s.EndTime,
                s.Venue.Name,
                s.Section.CourseOffering.Course.Code,
                s.Section.CourseOffering.Course.Title,
                s.Section.SectionNumber,
                s.EffectiveTA.Name,
                s.Status
            ))
            .ToListAsync(ct);

        var records = await context
            .AttendanceRecords.Where(r =>
                r.StudentId == query.StudentId && sectionIds.Contains(r.Session.SectionId)
            )
            .OrderByDescending(r => r.Session.Date)
            .ThenByDescending(r => r.Session.StartTime)
            .Select(r => new AttendanceDto(
                r.ActualSectionSessionId,
                r.Session.SectionId,
                r.Session.Date,
                r.Session.Section.CourseOffering.Course.Code,
                r.Session.Section.CourseOffering.Course.Title,
                r.Session.Section.SectionNumber,
                r.Status,
                r.IsGuest,
                r.ExcusedReason
            ))
            .ToListAsync(ct);

        return new Response(
            student,
            sections,
            schedule,
            records,
            BuildStats(records),
            records
                .GroupBy(r => r.SectionId)
                .Select(g =>
                {
                    var info = visible.First(v => v.SectionId == g.Key);
                    return new SectionStatDto(
                        g.Key,
                        info.SectionNumber,
                        info.Code,
                        info.Title,
                        g.Count(r => r.Status == AttendanceStatus.Present),
                        g.Count(r => r.Status == AttendanceStatus.Absent),
                        g.Count(r => r.Status == AttendanceStatus.Late),
                        g.Count(r => r.Status == AttendanceStatus.Excused),
                        Rate(g.Count(r => r.Status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused), g.Count())
                    );
                })
                .OrderBy(s => s.CourseCode)
                .ToList()
        );
    }

    private static StatsDto BuildStats(IReadOnlyList<AttendanceDto> records) =>
        new(
            records.Count,
            records.Count(r => r.Status == AttendanceStatus.Present),
            records.Count(r => r.Status == AttendanceStatus.Absent),
            records.Count(r => r.Status == AttendanceStatus.Late),
            records.Count(r => r.Status == AttendanceStatus.Excused),
            // المتأخر والمستأذن يُحتسبان حضورا.
            Rate(
                records.Count(r => r.Status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused),
                records.Count
            )
        );

    private static int Rate(int attended, int marked) =>
        marked == 0 ? 0 : (int)Math.Round(100.0 * attended / marked);
}
