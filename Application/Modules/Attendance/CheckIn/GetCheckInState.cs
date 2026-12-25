using Application.Authentication;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Attendance;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.CheckIn;

/// <summary>
/// The code a session already has, so a TA who reloads the sheet finds the QR still on screen
/// instead of a closed panel over a live window.
/// </summary>
public sealed class GetCheckInState(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settings
)
    : IResultRequestHandler<GetCheckInState.Query, CheckInCodeState>
{
    public sealed record Query(Guid SessionId, string? PublicBaseUrl) : IResultRequest<CheckInCodeState>;

    public async Task<Result<CheckInCodeState>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var session = await context.ActualSectionSessions.AccessibleSessionAsync(
            userContext,
            query.SessionId,
            ct
        );
        if (session is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        var now = DateTimeOffset.UtcNow;
        var rotateSeconds = (await settings.GetAsync(ct)).CheckInRotateSeconds;

        var code = await context.AttendanceCheckInCodes
            .AsNoTracking()
            .Where(x =>
                x.ActualSectionSessionId == session.Id
                && x.RevokedAt == null
                && x.ExpiresAt > now
            )
            .OrderByDescending(x => x.OpensAt)
            .FirstOrDefaultAsync(ct);

        return await CheckInCodes.BuildAsync(
            context,
            session.Id,
            session.SectionId,
            code,
            query.PublicBaseUrl,
            now,
            rotateSeconds,
            ct
        );
    }
}
