using Application.Authentication;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.CheckIn;

/// <summary>
/// Opens QR check-in for one session: issues a fresh code and retires whatever was live before,
/// so the QR on screen is always the only one that works.
/// </summary>
/// <remarks>
/// Not an <c>IGuardArchivedYear</c> command on purpose: issuing a code writes nothing the
/// archive is about. The row a student creates is guarded on the student's own command.
/// </remarks>
public sealed class OpenCheckInCode(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settingsStore
)
    : IResultRequestHandler<OpenCheckInCode.Command, CheckInCodeState>
{
    public sealed record Command(Guid SessionId, string? PublicBaseUrl)
        : IResultRequest<CheckInCodeState>;

    public async Task<Result<CheckInCodeState>> Handle(
        Command command,
        CancellationToken ct = default
    )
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

        var now = DateTimeOffset.UtcNow;

        // Retire in the same save as the new code: a session never has two live codes.
        var live = await context.AttendanceCheckInCodes
            .Where(x => x.ActualSectionSessionId == session.Id && x.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var previous in live)
            previous.RevokedAt = now;

        // The window length is the TA's setting: a roll call is a minute or two, a lab may
        // want longer. The rotating code inside it changes every 30 seconds regardless.
        var settings = await settingsStore.GetAsync(ct);
        var minutes =
            settings.CheckInWindowMinutes > 0
                ? settings.CheckInWindowMinutes
                : AttendanceCheckInCode.DefaultWindowMinutes;

        var code = new AttendanceCheckInCode
        {
            ActualSectionSessionId = session.Id,
            Token = CheckInToken.NewSecret(),
            PublicId = await UniquePublicIdAsync(ct),
            OpensAt = now,
            ExpiresAt = now.AddMinutes(minutes),
            IssuedBy_Id = userContext.UserId,
        };
        context.AttendanceCheckInCodes.Add(code);
        await context.SaveChangesAsync(ct);

        return await CheckInCodes.BuildAsync(
            context,
            session.Id,
            session.SectionId,
            code,
            command.PublicBaseUrl,
            now,
            (await settingsStore.GetAsync(ct)).CheckInRotateSeconds,
            ct
        );
    }

    /// <summary>
    /// A phone types nothing, but the token still has to be unguessable and unique: 80 bits of
    /// randomness, checked against the index before it is used.
    /// </summary>
    private async Task<string> UniquePublicIdAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var publicId = CheckInToken.NewPublicId();
            if (!await context.AttendanceCheckInCodes.AnyAsync(x => x.PublicId == publicId, ct))
                return publicId;
        }

        throw new InvalidOperationException("Could not allocate a unique attendance check-in id.");
    }
}
