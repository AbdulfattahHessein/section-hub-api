using Api.Common.Bases;
using Application.Features.AssessmentItems;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Grading;

[Route("api/assessment-items")]
public sealed class AssessmentItemsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.AssessmentItems.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetItems(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.AssessmentItems.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetItem(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.AssessmentItems.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateItem(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.AssessmentItems.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateItem(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.AssessmentItems.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteItem(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
