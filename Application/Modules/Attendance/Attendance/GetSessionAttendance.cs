using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Attendance;

public sealed class GetSessionAttendance(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetSessionAttendance.Query, List<GetSessionAttendance.Response>>
{
    public sealed record Query(Guid SessionId) : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid StudentId { get; init; }
        public required string Name { get; init; }
        public string? UniversityCode { get; init; }
        public AttendanceStatus? Status { get; init; }
        public required bool IsGuest { get; init; }
        public string? ExcusedReason { get; init; }
    };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var session = await context.ActualSectionSessions.AccessibleSessionAsync(
            userContext,
            query.SessionId,
            ct
        );
        if (session is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        var roster = await context
            .SectionEnrollments.Where(x => x.SectionId == session.SectionId)
            .Select(x => new
            {
                x.StudentId,
                x.Student.Name,
                x.Student.UniversityCode,
            })
            .ToListAsync(ct);

        var records = await context
            .AttendanceRecords.AsNoTracking()
            .Where(x => x.ActualSectionSessionId == session.Id)
            .ToDictionaryAsync(x => x.StudentId, ct);

        var result = roster
            .Select(s =>
            {
                records.TryGetValue(s.StudentId, out var r);
                return new Response
                {
                    StudentId = s.StudentId,
                    Name = s.Name,
                    UniversityCode = s.UniversityCode,
                    Status = r?.Status,
                    IsGuest = r?.IsGuest ?? false,
                    ExcusedReason = r?.ExcusedReason,
                };
            })
            .ToList();

        // Enrolled guests who are not members of this section.
        var rosterIds = roster.Select(x => x.StudentId).ToHashSet();
        var guests = await context
            .AttendanceRecords.Where(x =>
                x.ActualSectionSessionId == session.Id && !rosterIds.Contains(x.StudentId)
            )
            .Select(x => new Response
            {
                StudentId = x.StudentId,
                Name = x.Student.Name,
                UniversityCode = x.Student.UniversityCode,
                Status = x.Status,
                IsGuest = true,
                ExcusedReason = x.ExcusedReason,
            })
            .ToListAsync(ct);

        result.AddRange(guests);
        return result.OrderBy(x => x.Name).ToList();
    }
}
