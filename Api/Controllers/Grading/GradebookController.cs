using Api.Common.Bases;
using Application.Features.GradeRecords;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Grading;

[Route("api/gradebook")]
public sealed class GradebookController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.GradeRecords.View)]
    [HttpGet("offerings/{offeringId:guid}")]
    public async Task<ActionResult<GetGradebook.Response>> GetGradebook(
        Guid offeringId,
        [FromQuery] Guid? sectionId,
        CancellationToken ct
    ) => await HandleAsync(new GetGradebook.Query(offeringId, sectionId), ct);

    [HasPermission(Permissions.GradeRecords.View)]
    [HttpGet("offerings/{offeringId:guid}/students/{studentId:guid}")]
    public async Task<ActionResult<GetTranscript.Response>> GetTranscript(
        Guid offeringId,
        Guid studentId,
        CancellationToken ct
    ) => await HandleAsync(new GetTranscript.Query(offeringId, studentId), ct);

    [HasPermission(Permissions.GradeRecords.Update)]
    [HttpPut("records")]
    public async Task<ActionResult<BaseResponse>> UpsertRecord(
        Upsert.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Bonus.Create)]
    [HttpPost("bonus")]
    public async Task<ActionResult<BaseResponse>> GrantBonus(
        GrantBonus.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Bonus.Delete)]
    [HttpDelete("bonus/{id:guid}")]
    public async Task<ActionResult<BaseResponse>> RevokeBonus(Guid id, CancellationToken ct) =>
        await HandleAsync(new RevokeBonus.Command(id), ct);
}
