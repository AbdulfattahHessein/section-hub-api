using Api.Common.Bases;
using Application.Features.GradeRecords;
using Domain.Common;
using Domain.Modules.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(Roles = $"{Role.Names.Admin},{Role.Names.LeadInstructor},{Role.Names.TA},{Role.Names.Student}")]
[Route("api/gradebook")]
public sealed class GradebookController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet("offerings/{offeringId:guid}")]
    public async Task<ActionResult<GetGradebook.Response>> GetGradebook(
        Guid offeringId,
        [FromQuery] Guid? sectionId,
        CancellationToken ct
    ) => await HandleAsync(new GetGradebook.Query(offeringId, sectionId), ct);

    [HttpGet("offerings/{offeringId:guid}/students/{studentId:guid}")]
    public async Task<ActionResult<GetTranscript.Response>> GetTranscript(
        Guid offeringId,
        Guid studentId,
        CancellationToken ct
    ) => await HandleAsync(new GetTranscript.Query(offeringId, studentId), ct);

    [HttpPut("records")]
    public async Task<ActionResult<BaseResponse>> UpsertRecord(
        Upsert.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPost("bonus")]
    public async Task<ActionResult<BaseResponse>> GrantBonus(
        GrantBonus.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpDelete("bonus/{id:guid}")]
    public async Task<ActionResult<BaseResponse>> RevokeBonus(Guid id, CancellationToken ct) =>
        await HandleAsync(new RevokeBonus.Command(id), ct);
}
