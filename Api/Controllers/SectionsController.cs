using Api.Common.Bases;
using Application.Features.Sections;
using Domain.Common;
using Domain.Modules.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize]
[Route("api/sections")]
public sealed class SectionsController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetSections(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetSection(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateSection(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateSection(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteSection(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);

    [HttpPost("{id:guid}/staff")]
    public async Task<ActionResult<BaseResponse>> AssignTA(
        Guid id,
        AssignTA.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { SectionId = id }, ct);

    [HttpDelete("{id:guid}/staff/{taId:guid}")]
    public async Task<ActionResult<BaseResponse>> RemoveTA(
        Guid id,
        Guid taId,
        CancellationToken ct
    ) => await HandleAsync(new RemoveTA.Command(id, taId), ct);
}
