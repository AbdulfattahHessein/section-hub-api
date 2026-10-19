using Api.Common.Bases;
using Application.Modules.Students.StudentProfiles;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Students;

[Route("api/student-profiles")]
public sealed class StudentProfilesController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.StudentProfiles.View)]
    [HttpGet("{studentId:guid}/summary")]
    public async Task<ActionResult<GetSummary.Response>> GetSummary(
        Guid studentId,
        [FromQuery] Guid? termId,
        CancellationToken ct
    ) => await HandleAsync(new GetSummary.Query(studentId, termId), ct);

    [HasPermission(Permissions.StudentProfiles.View)]
    [HttpGet("{studentId:guid}/schedule")]
    public async Task<ActionResult<GetSchedule.Response>> GetSchedule(
        Guid studentId,
        [FromQuery] Guid? termId,
        CancellationToken ct
    ) => await HandleAsync(new GetSchedule.Query(studentId, termId), ct);

    [HasPermission(Permissions.StudentProfiles.View)]
    [HttpGet("{studentId:guid}/attendance")]
    public async Task<ActionResult<GetAttendance.Response>> GetAttendance(
        Guid studentId,
        [FromQuery] Guid? termId,
        CancellationToken ct
    ) => await HandleAsync(new GetAttendance.Query(studentId, termId), ct);

    [HasPermission(Permissions.StudentProfiles.View)]
    [HttpGet("{studentId:guid}/grades")]
    public async Task<ActionResult<GetGrades.Response>> GetGrades(
        Guid studentId,
        [FromQuery] Guid? termId,
        CancellationToken ct
    ) => await HandleAsync(new GetGrades.Query(studentId, termId), ct);
}
