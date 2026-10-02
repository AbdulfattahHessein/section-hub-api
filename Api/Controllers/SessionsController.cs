using Api.Common.Bases;
using Application.Features.Sessions;
using Domain.Common;
using Domain.Modules.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize]
[Route("api/sessions")]
public sealed class SessionsController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetSessions(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetSession(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateSession(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateSession(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpPost("makeup")]
    public async Task<ActionResult<BaseResponse>> CreateMakeup(
        Makeup.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPut("{id:guid}/substitute")]
    public async Task<ActionResult<BaseResponse>> Substitute(
        Guid id,
        Substitute.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);
}
