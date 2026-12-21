using Api.Common.Bases;
using Application.Modules.Attendance.Settings;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Attendance;

/// <summary>The absence thresholds behind the warnings - read and tuned by an administrator.</summary>
[Route("api/attendance/settings")]
public sealed class AttendanceSettingsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Attendance.Settings)]
    [HttpGet]
    public async Task<ActionResult<GetSettings.Response>> Get(CancellationToken ct) =>
        await HandleAsync(new GetSettings.Query(), ct);

    [HasPermission(Permissions.Attendance.Settings)]
    [HttpPut]
    public async Task<ActionResult> Update(UpdateSettings.Command command, CancellationToken ct) =>
        await HandleNoContentAsync(command, ct);
}
