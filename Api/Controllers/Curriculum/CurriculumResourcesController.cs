using Api.Common.Bases;
using Application.Features.CurriculumResources;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Curriculum;

[Route("api/curriculum-resources")]
public sealed class CurriculumResourcesController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.CurriculumResources.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetResources(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.CurriculumResources.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetResource(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.CurriculumResources.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateResource(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.CurriculumResources.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateResource(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.CurriculumResources.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteResource(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
