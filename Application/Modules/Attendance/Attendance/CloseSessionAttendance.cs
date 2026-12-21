using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Attendance;

/// <summary>
/// Signs a session's sheet off. Nothing moves afterwards until someone reopens it, which is
/// what makes the number safe to compute grades from: a rate that keeps changing under a
/// published mark is worse than a late correction.
/// </summary>
/// <remarks>
/// Any TA who can mark the session may close it — that is the routine end of the task. Reopening
/// is the exception and asks more (see <see cref="ReopenSessionAttendance"/>).
/// </remarks>
public sealed class CloseSessionAttendance(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<CloseSessionAttendance.Command, BaseResponse>
{
    public sealed record Command(Guid SessionId) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSessionAsync(db, SessionId, ct);
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        // Tracked on purpose: this handler writes to the session itself (the read helpers are
        // AsNoTracking, which would make the update a silent no-op).
        var session = await context
            .ActualSectionSessions.WhereAccessible(userContext)
            .SingleOrDefaultAsync(x => x.Id == command.SessionId, ct);
        if (session is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        if (!session.AcceptsAttendance)
            return ActualSectionSession.Errors.AttendanceOnCancelled();

        // Two people pressing approve is not an error: the sheet is already where they want it.
        if (session.IsAttendanceClosed)
            return new BaseResponse(session.Id);

        var marked = await context.AttendanceRecords.AnyAsync(
            x => x.ActualSectionSessionId == session.Id,
            ct
        );
        if (!marked)
            return ActualSectionSession.Errors.NothingToApprove();

        // Every enrolled student needs an explicit mark: an unmarked row is neither
        // present nor absent, and signing off would publish a sheet with holes in it.
        var unmarked = await context
            .SectionEnrollments.Where(x => x.SectionId == session.SectionId)
            .Where(x =>
                !context.AttendanceRecords.Any(r =>
                    r.ActualSectionSessionId == session.Id && r.StudentId == x.StudentId
                )
            )
            .CountAsync(ct);
        if (unmarked > 0)
            return ActualSectionSession.Errors.UnmarkedStudents(unmarked);

        session.AttendanceClosedAt = DateTimeOffset.UtcNow;
        session.AttendanceClosedBy_Id = userContext.UserId;
        // The reason explained why the sheet was open again; the sign-off closes that chapter.
        session.AttendanceEditReason = null;
        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
