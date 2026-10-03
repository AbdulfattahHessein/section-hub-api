using Api.Common.Bases;
using Application.Features.StudentProfiles;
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
    [HttpGet("{studentId:guid}")]
    public async Task<ActionResult<GetProfile.Response>> GetProfile(
        Guid studentId,
        [FromQuery] Guid? termId,
        CancellationToken ct
    ) => await HandleAsync(new GetProfile.Query(studentId, termId), ct);
}
