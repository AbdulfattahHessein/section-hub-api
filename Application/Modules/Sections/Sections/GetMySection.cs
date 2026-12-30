using Application.Authentication;
using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sections;

/// <summary>
/// One section as the student sitting in it sees it: the course, the meeting time, the TA,
/// the sessions and the student's own row on each of them.
/// </summary>
/// <remarks>
/// Read-only and strictly own data. The roster, the sheet and every staff action stay behind
/// the staff endpoints; a student page that showed classmates' names would hand one student
/// another student's attendance. Enrollment is the permission: a section the caller does not
/// sit in answers exactly like a section that does not exist.
/// </remarks>
public sealed class GetMySection(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settingsStore
) : IResultRequestHandler<GetMySection.Query, GetMySection.Response>
{
    public sealed record Query(Guid SectionId) : IResultRequest<Response>;

    public sealed record SlotDto(
        DayOfWeek DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime,
        string VenueName
    );

    public sealed record StaffDto(string Name, bool IsPrimary);

    public sealed record SessionDto(
        Guid Id,
        int WeekNumber,
        DateOnly Date,
        TimeOnly StartTime,
        TimeOnly EndTime,
        string VenueName,
        SessionStatus Status,
        AttendanceStatus? MyStatus,
        bool IsClosed
    );

    public sealed record StandingDto(
        int Marked,
        int Present,
        int Late,
        int Excused,
        int Absent,
        int Rate,
        int AbsencePercent,
        string Level,
        int WarningPercent,
        int DenialPercent,
        int TotalSessions,
        int Unmarked,
        /// <summary>The term's teaching weeks — the denominator behind the percentage, as everywhere else.</summary>
        int TeachingWeeks
    );

    public sealed record Response(
        Guid SectionId,
        string SectionNumber,
        string CourseCode,
        string CourseTitle,
        List<SlotDto> Slots,
        List<StaffDto> Staff,
        StandingDto Standing,
        List<SessionDto> Sessions
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;

        var enrolled = await context.SectionEnrollments.AsNoTracking()
            .AnyAsync(e => e.SectionId == query.SectionId && e.StudentId == me, ct);
        if (!enrolled)
            return Section.Errors.NotFound(query.SectionId);

        var section = await context
            .Sections.AsNoTracking()
            .Where(x => x.Id == query.SectionId)
            .Select(x => new
            {
                x.Id,
                x.SectionNumber,
                CourseCode = x.CourseOffering.Course.Code,
                CourseTitle = x.CourseOffering.Course.Title,
            })
            .SingleOrDefaultAsync(ct);

        if (section is null)
            return Section.Errors.NotFound(query.SectionId);

        var slots = await context
            .SectionScheduleSlots.AsNoTracking()
            .Where(s => s.SectionId == section.Id)
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .Select(s => new SlotDto(s.DayOfWeek, s.StartTime, s.EndTime, s.Venue.Name))
            .ToListAsync(ct);

        var staff = await context
            .SectionStaff.AsNoTracking()
            .Where(s => s.SectionId == section.Id)
            .OrderByDescending(s => s.IsPrimary)
            .Select(s => new StaffDto(s.TA.Name, s.IsPrimary))
            .ToListAsync(ct);

        var sessions = await context
            .ActualSectionSessions.AsNoTracking()
            .Where(s => s.SectionId == section.Id)
            .OrderByDescending(s => s.Date)
            .ThenByDescending(s => s.StartTime)
            .Select(s => new
            {
                s.Id,
                s.WeekNumber,
                s.Date,
                s.StartTime,
                s.EndTime,
                VenueName = s.Venue.Name,
                s.Status,
                IsClosed = s.AttendanceClosedAt != null,
            })
            .ToListAsync(ct);

        var sessionIds = sessions.Select(s => s.Id).ToList();
        var myStatus = sessionIds.Count == 0
            ? new Dictionary<Guid, AttendanceStatus>()
            : await context
                .AttendanceRecords.AsNoTracking()
                .Where(r => r.StudentId == me && sessionIds.Contains(r.ActualSectionSessionId))
                .Select(r => new { r.ActualSectionSessionId, r.Status })
                .ToDictionaryAsync(r => r.ActualSectionSessionId, r => r.Status, ct);

        var sessionRows = sessions
            .Select(s => new SessionDto(
                s.Id,
                s.WeekNumber,
                s.Date,
                s.StartTime,
                s.EndTime,
                s.VenueName,
                s.Status,
                myStatus.TryGetValue(s.Id, out var st) ? st : null,
                s.IsClosed
            ))
            .ToList();

        // The same numbers the warning notifications and the dashboard banner use, so the
        // section page cannot disagree with the message that sent the student here.
        var settings = await settingsStore.GetAsync(ct);
        var marks = await context
            .AttendanceRecords.AsNoTracking()
            .Countable()
            .Where(r => r.StudentId == me && (r.HomeSectionId ?? r.Session.SectionId) == section.Id)
            .Select(r => r.Status)
            .ToListAsync(ct);

        var present = marks.Count(s => s == AttendanceStatus.Present);
        var absent = marks.Count(s => s == AttendanceStatus.Absent);
        var late = marks.Count(s => s == AttendanceStatus.Late);
        var excused = marks.Count(s => s == AttendanceStatus.Excused);
        var marked = present + absent + late + excused;
        var attended = present + late + excused;
        var rate = AttendancePolicy.AttendancePercent(attended, marked);
        // Absence is measured against the term's teaching weeks, the same rule the student's home
        // card and the printed sheet use: dividing by the sessions marked so far put this page at
        // 25% while the card said 23% on the same morning, and the two levels disagreed.
        var teachingWeeks = await context.ForSectionsAsync([section.Id], ct);
        var absencePercent = TermWeeks.AbsencePercent(absent, teachingWeeks, marked);
        var level =
            absencePercent >= settings.DenialAbsencePercent
                ? "denial"
                : absencePercent >= settings.WarningAbsencePercent
                    ? "warning"
                    : "none";

        var totalSessions = sessions.Count(s => s.Status != SessionStatus.Cancelled);

        return new Response(
            section.Id,
            section.SectionNumber,
            section.CourseCode,
            section.CourseTitle,
            slots,
            staff,
            new StandingDto(
                marked,
                present,
                late,
                excused,
                absent,
                rate,
                absencePercent,
                level,
                settings.WarningAbsencePercent,
                settings.DenialAbsencePercent,
                totalSessions,
                Math.Max(0, totalSessions - marked),
                teachingWeeks
            ),
            sessionRows
        );
    }
}
