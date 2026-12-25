using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.CheckIn;

/// <summary>
/// Stops or restarts the rotation of a live check-in code. A paused code holds the value it had
/// at that moment, so the QR on the projector stays scannable while the TA talks a student
/// through it; resuming puts the clock back in charge.
/// </summary>
public sealed class SetRotationPause(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<SetRotationPause.Command, BaseResponse>
{
    public sealed record Command(Guid SessionId, bool Paused) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(
        Command command,
        CancellationToken ct = default
    )
    {
        var session = await context.ActualSectionSessions
            .WhereAccessible(userContext)
            .SingleOrDefaultAsync(x => x.Id == command.SessionId, ct);
        if (session is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        var live = await context.AttendanceCheckInCodes
            .Where(x => x.ActualSectionSessionId == session.Id && x.RevokedAt == null)
            .ToListAsync(ct);

        // Nothing to pause: the panel reloads and shows the closed window it actually has.
        if (live.Count == 0)
            return new BaseResponse(session.Id);

        var now = DateTimeOffset.UtcNow;
        foreach (var code in live)
        {
            // Pausing twice keeps the original instant, so a double click cannot shift the code.
            if (command.Paused)
                code.PausedAt ??= now;
            else
                code.PausedAt = null;
        }

        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
