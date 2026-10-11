using Api.Common.Bases;
using Application.Features.Permissions;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Identity;

[Route("api/permissions")]
public sealed class PermissionsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.PermissionsResource.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetPermissions(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.PermissionsResource.View)]
    [HttpGet("stats")]
    public async Task<ActionResult<GetStats.Response>> GetPermissionsStats(CancellationToken ct) =>
        await HandleAsync(new GetStats.Query(), ct);

    [HasPermission(Permissions.PermissionsResource.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetPermission(
        Guid id,
        CancellationToken ct
    ) => await HandleAsync(new GetById.Query(id), ct);

    // Own effective permissions for UI visibility. Any authenticated user.
    [HttpGet("mine")]
    public async Task<ActionResult<List<string>>> GetMyPermissions(CancellationToken ct) =>
        await HandleAsync(new Mine.Query(), ct);

    [HasPermission(Permissions.PermissionsResource.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult> UpdatePermission(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command with { Id = id }, ct);
}
