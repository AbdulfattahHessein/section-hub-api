using Application.Authentication;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Students.StudentProfiles;

/// <summary>
/// Student's attendance log across visible sections (newest first).
/// </summary>
public sealed class GetAttendance(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAttendance.Query, GetAttendance.Response>
{
    public sealed record Query(Guid StudentId, Guid? TermId) : IResultRequest<Response>;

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

    public sealed record Response(IReadOnlyList<AttendanceDto> Attendance);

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
        var (_, visible) = scope.Value;

        var sectionIds = visible.Select(e => e.SectionId).ToList();

        var records = await context
            .AttendanceRecords.Countable()
            .Where(r =>
                r.StudentId == query.StudentId
                && (
                    sectionIds.Contains(r.Session.SectionId)
                    || (r.HomeSectionId != null && sectionIds.Contains(r.HomeSectionId.Value))
                )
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

        return new Response(records);
    }
}
