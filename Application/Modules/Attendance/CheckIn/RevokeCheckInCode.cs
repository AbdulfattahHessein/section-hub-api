using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.CheckIn;

/// <summary>
/// Ends QR check-in for the session. The sheet itself is untouched: rows already confirmed stay
/// where they are, and the TA carries on marking the rest by hand.
/// </summary>
public sealed class RevokeCheckInCode(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<RevokeCheckInCode.Command, BaseResponse>
{
    public sealed record Command(Guid SessionId) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(
        Command command,
        CancellationToken ct = default
    )
    {
        // Tracked: this handler writes to the code rows it reads.
        var session = await context.ActualSectionSessions
            .WhereAccessible(userContext)
            .SingleOrDefaultAsync(x => x.Id == command.SessionId, ct);
        if (session is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        var now = DateTimeOffset.UtcNow;
        var live = await context.AttendanceCheckInCodes
            .Where(x => x.ActualSectionSessionId == session.Id && x.RevokedAt == null)
            .ToListAsync(ct);

        // Closing twice is not an error: the window is already where the caller wants it.
        if (live.Count == 0)
            return new BaseResponse(session.Id);

        foreach (var code in live)
            code.RevokedAt = now;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
