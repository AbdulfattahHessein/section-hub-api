using Api.Common.Bases;
using Application.Modules.Sections.Sessions;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Sections;

[Route("api/sessions")]
public sealed class SessionsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Sessions.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetSessions(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Sessions.View)]
    [HttpGet("stats")]
    public async Task<ActionResult<GetStats.Response>> GetSessionsStats(
        [FromQuery] GetStats.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Sessions.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetSession(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.Sessions.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateSession(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Sessions.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult> UpdateSession(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Sessions.Create)]
    [HttpPost("makeup")]
    public async Task<ActionResult<BaseResponse>> CreateMakeup(
        Makeup.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Sessions.Update)]
    [HttpPut("{id:guid}/substitute")]
    public async Task<ActionResult> Substitute(
        Guid id,
        Substitute.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Sessions.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> DeleteSession(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Delete.Command(id), ct);
}
