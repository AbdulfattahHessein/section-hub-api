using Api.Common.Bases;
using Application.Features.Enrollments;
using Domain.Common;
using Domain.Modules.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(Roles = $"{Role.Names.Admin},{Role.Names.LeadInstructor}")]
[Route("api/sections/{sectionId:guid}/enrollments")]
public sealed class EnrollmentsController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<List<GetRoster.Response>>> GetRoster(
        Guid sectionId,
        CancellationToken ct
    ) => await HandleAsync(new GetRoster.Query(sectionId), ct);

    [HttpPost]
    public async Task<ActionResult<Enroll.Response>> Enroll(
        Guid sectionId,
        Enroll.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { SectionId = sectionId }, ct);

    [HttpDelete("{studentId:guid}")]
    public async Task<ActionResult<BaseResponse>> Unenroll(
        Guid sectionId,
        Guid studentId,
        CancellationToken ct
    ) => await HandleAsync(new Unenroll.Command(sectionId, studentId), ct);
}
