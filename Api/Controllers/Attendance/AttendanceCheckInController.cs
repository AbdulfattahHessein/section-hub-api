using Api.Common.Bases;
using Application.Modules.Attendance.CheckIn;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Attendance;

/// <summary>
/// The student's side of QR attendance: what the code opens, and confirming with it. These are
/// the only attendance endpoints a student calls, and they need no permission — being enrolled
/// in the section is the check, and the handler makes it.
/// </summary>
[Route("api/attendance/check-in")]
public sealed class AttendanceCheckInController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet("{token}")]
    public async Task<ActionResult<PreviewCheckIn.Response>> Preview(
        string token,
        CancellationToken ct
    ) => await HandleAsync(new PreviewCheckIn.Query(token), ct);

    public sealed record SubmitBody(string Token);

    [HttpPost]
    public async Task<ActionResult<SubmitCheckIn.Response>> Submit(
        SubmitBody body,
        CancellationToken ct
    ) => await HandleAsync(new SubmitCheckIn.Command(body.Token, ClientIp()), ct);

    /// <summary>
    /// The address the confirmation came from. Behind the hosting proxy the connection is the
    /// proxy's, so the forwarded header is the honest answer when it is there.
    /// </summary>
    private string? ClientIp()
    {
        var forwarded = Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwarded))
            return forwarded.Split(',')[0].Trim();

        return Request.HttpContext.Connection.RemoteIpAddress?.ToString();
    }
}
