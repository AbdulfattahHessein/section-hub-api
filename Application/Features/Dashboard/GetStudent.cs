using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Dashboard;

/// <summary>
/// Student home: my sections, attendance rate, upcoming sessions,
/// and unread notifications. Strictly the caller's own data.
/// </summary>
public sealed class GetStudent(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStudent.Query, GetStudent.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record UpcomingSessionDto(
        Guid SessionId,
        string SectionNumber,
        string CourseCode,
        string CourseTitle,
        DateOnly Date,
        TimeOnly StartTime,
        TimeOnly EndTime,
        string VenueName,
        SessionStatus Status
    );

    public sealed record EnrolledSectionDto(
        Guid SectionId,
        string SectionNumber,
        string CourseCode,
        string CourseTitle
    );

    public sealed record Response(
        int EnrolledSectionsCount,
        int AttendanceRate,
        int MarkedCount,
        int AbsentCount,
        int UnreadNotificationsCount,
        List<UpcomingSessionDto> UpcomingSessions,
        List<EnrolledSectionDto> MySections
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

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

        var sectionIds = enrollments.Select(e => e.SectionId).ToList();

        var upcoming = await context
            .ActualSectionSessions.Where(s =>
                sectionIds.Contains(s.SectionId)
                && s.Date >= today
                && s.Status != SessionStatus.Cancelled
            )
            .OrderBy(s => s.Date)
            .ThenBy(s => s.StartTime)
            .Take(5)
            .Select(s => new UpcomingSessionDto(
                s.Id,
                s.Section.SectionNumber,
                s.Section.CourseOffering.Course.Code,
                s.Section.CourseOffering.Course.Title,
                s.Date,
                s.StartTime,
                s.EndTime,
                s.Venue.Name,
                s.Status
            ))
            .ToListAsync(ct);

        var records = await context
            .AttendanceRecords.Where(r => r.StudentId == me && sectionIds.Contains(r.Session.SectionId))
            .Select(r => r.Status)
            .ToListAsync(ct);

        var marked = records.Count;
        var attended = records.Count(s =>
            s is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused
        );
        // المتأخر والمستأذن يُحتسبان حضورا (نفس معادلة البروفايل).
        var rate = marked == 0 ? 0 : (int)Math.Round(100.0 * attended / marked);
        var absent = records.Count(s => s == AttendanceStatus.Absent);

        var unread = await context.Notifications.CountAsync(
            n => n.UserId == me && !n.IsRead,
            ct
        );

        return new Response(
            enrollments.Count,
            rate,
            marked,
            absent,
            unread,
            upcoming,
            enrollments
                .Select(e => new EnrolledSectionDto(e.SectionId, e.SectionNumber, e.Code, e.Title))
                .OrderBy(s => s.CourseCode)
                .ToList()
        );
    }
}
