using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Attendance;

/// <summary>
/// Reopens a signed-off sheet. The reason is mandatory because the audit trail should answer
/// "why did last week's number change?" without asking a person; the audit log keeps who and
/// when, and the session keeps the reason itself so the screen can show it.
/// </summary>
/// <remarks>
/// Anyone who can mark the session may reopen it: freezing the sheet is about the published
/// number, not about rank, and a rule that only the session's own TA can fix a typo would
/// strand the section whenever that TA is away.
/// </remarks>
public sealed class ReopenSessionAttendance(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<ReopenSessionAttendance.Command, BaseResponse>
{
    public sealed record Command(Guid SessionId, string Reason)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSessionAsync(db, SessionId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SessionId).NotEmpty();
            RuleFor(x => x.Reason)
                .NotEmpty()
                .WithMessage("سبب التعديل إجباري.")
                .MaximumLength(500)
                .WithMessage("سبب التعديل أطول من 500 حرف.");
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        // Tracked on purpose: the reopen writes to the session row itself.
        var session = await context
            .ActualSectionSessions.WhereAccessible(userContext)
            .SingleOrDefaultAsync(x => x.Id == command.SessionId, ct);
        if (session is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        if (string.IsNullOrWhiteSpace(command.Reason))
            return ActualSectionSession.Errors.ReopenReasonRequired();

        // The sheet is already open: nothing to undo, and a stale button should not stall the TA.
        if (!session.IsAttendanceClosed)
            return new BaseResponse(session.Id);

        session.AttendanceClosedAt = null;
        session.AttendanceClosedBy_Id = null;
        session.AttendanceEditReason = command.Reason.Trim();

        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
