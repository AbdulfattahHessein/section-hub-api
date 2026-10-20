using Api.Common.Bases;
using Application.Modules.Attendance.Attendance;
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
}
