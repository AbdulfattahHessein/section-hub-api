using Api.Common.Bases;
using Application.Modules.Attendance.Attendance;
using Application.Modules.Attendance.CheckIn;
using Domain.Common;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Attendance;

[Route("api/attendance")]
public sealed class AttendanceController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("mark")]
    public async Task<ActionResult<BaseResponse>> Mark(
        Mark.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/marks")]
    public async Task<ActionResult<SaveSessionAttendance.Response>> SaveSessionMarks(
        Guid sessionId,
        SaveSessionAttendance.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { SessionId = sessionId }, ct);

    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/mark-all-present")]
    public async Task<ActionResult<MarkAllPresent.Response>> MarkAllPresent(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new MarkAllPresent.Command(sessionId), ct);

    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/close")]
    public async Task<ActionResult<BaseResponse>> CloseSession(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new CloseSessionAttendance.Command(sessionId), ct);

    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/reopen")]
    public async Task<ActionResult<BaseResponse>> ReopenSession(
        Guid sessionId,
        ReopenSessionAttendance.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { SessionId = sessionId }, ct);

    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("sessions/{sessionId:guid}")]
    public async Task<ActionResult<List<GetSessionAttendance.Response>>> GetSessionAttendance(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new GetSessionAttendance.Query(sessionId), ct);

    /// <summary>Opens QR check-in (or rotates the code if one is already live).</summary>
    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/check-in-code")]
    public async Task<ActionResult<CheckInCodeState>> OpenCheckIn(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new OpenCheckInCode.Command(sessionId, PublicOrigin()), ct);

    /// <summary>The code a session already has, so a reload keeps the QR on screen.</summary>
    [HasPermission(Permissions.Attendance.Create)]
    [HttpGet("sessions/{sessionId:guid}/check-in-code")]
    public async Task<ActionResult<CheckInCodeState>> GetCheckIn(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new GetCheckInState.Query(sessionId, PublicOrigin()), ct);

    /// <summary>Ends QR check-in. Rows already confirmed stay on the sheet.</summary>
    [HasPermission(Permissions.Attendance.Create)]
    [HttpDelete("sessions/{sessionId:guid}/check-in-code")]
    public async Task<ActionResult<BaseResponse>> CloseCheckIn(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new RevokeCheckInCode.Command(sessionId), ct);

    /// <summary>
    /// The address a phone should open. The QR must be absolute and the phone is not the caller,
    /// so it is built here: behind the hosting proxy the request can arrive as http, while the
    /// only address students can reach is https.
    /// </summary>
    private string PublicOrigin()
    {
        var host = Request.Host;
        var isLocal =
            host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.Host == "127.0.0.1"
            || host.Host == "::1";

        var scheme = isLocal ? Request.Scheme : "https";

        return $"{scheme}://{host.Value}";
    }
}
