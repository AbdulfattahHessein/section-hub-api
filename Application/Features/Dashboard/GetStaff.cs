using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Dashboard;

/// <summary>
/// Staff home (professors + TAs): my sections, upcoming sessions,
/// past sessions still missing attendance, and unread notifications.
/// Teaching scope only (staff or lead) — no enrolled-only rows.
/// </summary>
public sealed class GetStaff(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStaff.Query, GetStaff.Response>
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

    public sealed record UnmarkedSessionDto(
        Guid SessionId,
        string SectionNumber,
        string CourseCode,
        DateOnly Date
    );

    public sealed record Response(
        int SectionsCount,
        int UnmarkedPastSessionsCount,
        int UnreadNotificationsCount,
        List<UpcomingSessionDto> UpcomingSessions,
        List<UnmarkedSessionDto> UnmarkedSessions
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Null = unrestricted (admin).
        var scope = context.TeachingSectionIds(userContext);

        var sections = context.Sections.AsQueryable();
        if (scope is not null)
            sections = sections.Where(x => scope.Contains(x.Id));
        var sectionsCount = await sections.CountAsync(ct);

        var sessions = context.ActualSectionSessions.AsQueryable();
        if (scope is not null)
            sessions = sessions.Where(x => scope.Contains(x.SectionId));

        var upcoming = await sessions
            .Where(s =>
                s.Date >= today
                && (
                    s.Status == SessionStatus.Scheduled
                    || s.Status == SessionStatus.Rescheduled
                    || s.Status == SessionStatus.Makeup
                )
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

        var unmarkedQuery = sessions.Where(s =>
            s.Date < today && s.Status != SessionStatus.Cancelled
        );
        var unmarked = await unmarkedQuery
            .Where(s => !context.AttendanceRecords.Any(a => a.ActualSectionSessionId == s.Id))
            .CountAsync(ct);

        var unmarkedSessions = await unmarkedQuery
            .Where(s => !context.AttendanceRecords.Any(a => a.ActualSectionSessionId == s.Id))
            .OrderByDescending(s => s.Date)
            .Take(5)
            .Select(s => new UnmarkedSessionDto(
                s.Id,
                s.Section.SectionNumber,
                s.Section.CourseOffering.Course.Code,
                s.Date
            ))
            .ToListAsync(ct);

        var unread = await context.Notifications.CountAsync(
            n => n.UserId == me && !n.IsRead,
            ct
        );

        return new Response(sectionsCount, unmarked, unread, upcoming, unmarkedSessions);
    }
}
