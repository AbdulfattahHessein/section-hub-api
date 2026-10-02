using Api.Common.Bases;
using Application.Features.Enrollments;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Sections;

[Route("api/sections/{sectionId:guid}/enrollments")]
public sealed class EnrollmentsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Enrollments.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetRoster.Response>>> GetRoster(
        Guid sectionId,
        CancellationToken ct
    ) => await HandleAsync(new GetRoster.Query(sectionId), ct);

    [HasPermission(Permissions.Enrollments.Create)]
    [HttpPost]
    public async Task<ActionResult<Enroll.Response>> Enroll(
        Guid sectionId,
        Enroll.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { SectionId = sectionId }, ct);

    [HasPermission(Permissions.Enrollments.Delete)]
    [HttpDelete("{studentId:guid}")]
    public async Task<ActionResult<BaseResponse>> Unenroll(
        Guid sectionId,
        Guid studentId,
        CancellationToken ct
    ) => await HandleAsync(new Unenroll.Command(sectionId, studentId), ct);
}
