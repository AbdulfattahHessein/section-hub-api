using Api.Common.Bases;
using Application.Features.Terms;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Academic;

[Route("api/terms")]
public sealed class TermsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Terms.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetTerms(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Terms.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetTerm(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.Terms.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateTerm(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Terms.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateTerm(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Terms.Update)]
    [HttpPut("{id:guid}/current")]
    public async Task<ActionResult<BaseResponse>> SetCurrent(Guid id, CancellationToken ct) =>
        await HandleAsync(new SetCurrent.Command(id), ct);

    [HasPermission(Permissions.Terms.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteTerm(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
