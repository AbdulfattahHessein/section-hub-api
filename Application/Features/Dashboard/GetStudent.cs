using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Dashboard;

/// <summary>
/// Student home: my sections and unread notifications.
/// Strictly the caller's own data. Session-related info intentionally
/// lives off the dashboard: the official source is the fixed weekly
/// slots, not actual sessions.
/// </summary>
public sealed class GetStudent(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStudent.Query, GetStudent.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record EnrolledSectionDto(
        Guid SectionId,
        string SectionNumber,
        string CourseCode,
        string CourseTitle
    );

    public sealed record Response(
        int EnrolledSectionsCount,
        int UnreadNotificationsCount,
        List<EnrolledSectionDto> MySections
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

        var unread = await context.Notifications.CountAsync(
            n => n.UserId == me && !n.IsRead,
            ct
        );

        return new Response(
            enrollments.Count,
            unread,
            enrollments
                .Select(e => new EnrolledSectionDto(e.SectionId, e.SectionNumber, e.Code, e.Title))
                .OrderBy(s => s.CourseCode)
                .ToList()
        );
    }
}
