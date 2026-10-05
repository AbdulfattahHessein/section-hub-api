using Api.Common.Bases;
using Application.Features.Sections;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Sections;

[Route("api/sections")]
public sealed class SectionsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Sections.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetSections(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Sections.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetSection(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.TeachingLoad.View)]
    [HttpGet("teaching-load")]
    public async Task<ActionResult<List<TeachingLoad.RowDto>>> GetTeachingLoad(
        [FromQuery] TeachingLoad.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Sections.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateSection(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Sections.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateSection(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Sections.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteSection(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);

    [HasPermission(Permissions.Sections.Update)]
    [HttpPost("{id:guid}/staff")]
    public async Task<ActionResult<BaseResponse>> AssignTA(
        Guid id,
        AssignTA.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { SectionId = id }, ct);

    [HasPermission(Permissions.Sections.Update)]
    [HttpDelete("{id:guid}/staff/{taId:guid}")]
    public async Task<ActionResult<BaseResponse>> RemoveTA(Guid id, Guid taId, CancellationToken ct) =>
        await HandleAsync(new RemoveTA.Command(id, taId), ct);

    [HasPermission(Permissions.Sections.Update)]
    [HttpPut("{id:guid}/staff/primary")]
    public async Task<ActionResult<BaseResponse>> SetPrimary(
        Guid id,
        SetPrimary.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { SectionId = id }, ct);
}
