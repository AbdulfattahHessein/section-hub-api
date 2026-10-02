using Api.Common.Bases;
using Application.Features.AssessmentItems;
using Domain.Common;
using Domain.Modules.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(Roles = $"{Role.Names.Admin},{Role.Names.LeadInstructor}")]
[Route("api/assessment-items")]
public sealed class AssessmentItemsController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetItems(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetItem(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateItem(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateItem(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteItem(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
