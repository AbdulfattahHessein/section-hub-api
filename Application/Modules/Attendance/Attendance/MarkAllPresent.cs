using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Attendance;

public sealed class MarkAllPresent(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<MarkAllPresent.Command, MarkAllPresent.Response>
{
    public sealed record Command(Guid SessionId) : IResultRequest<Response>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSessionAsync(db, SessionId, ct);
    }

    public sealed record Response(int MarkedCount);

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        var session = await context.ActualSectionSessions.AccessibleSessionAsync(
            userContext,
            command.SessionId,
            ct
        );
        if (session is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        if (!session.AcceptsAttendance)
            return ActualSectionSession.Errors.AttendanceOnCancelled();

        if (session.IsAttendanceClosed)
            return ActualSectionSession.Errors.AttendanceClosed();

        var enrolledIds = await context
            .SectionEnrollments.Where(x => x.SectionId == session.SectionId)
            .Select(x => x.StudentId)
            .ToListAsync(ct);

        var existingIds = await context
            .AttendanceRecords.Where(x => x.ActualSectionSessionId == session.Id)
            .Select(x => x.StudentId)
            .ToListAsync(ct);

        var missing = enrolledIds.Except(existingIds).ToList();
        foreach (var id in missing)
            context.AttendanceRecords.Add(
                new AttendanceRecord
                {
                    ActualSectionSessionId = session.Id,
                    StudentId = id,
                    Status = AttendanceStatus.Present,
                }
            );

        await context.SaveChangesAsync(ct);

        return new Response(missing.Count);
    }
}
