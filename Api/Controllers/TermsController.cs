using Api.Common.Bases;
using Application.Features.Terms;
using Domain.Common;
using Domain.Modules.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(Roles = Role.Names.Admin)]
[Route("api/admin/terms")]
public sealed class TermsController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetTerms(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetTerm(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateTerm(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateTerm(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpPut("{id:guid}/current")]
    public async Task<ActionResult<BaseResponse>> SetCurrent(Guid id, CancellationToken ct) =>
        await HandleAsync(new SetCurrent.Command(id), ct);

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteTerm(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
