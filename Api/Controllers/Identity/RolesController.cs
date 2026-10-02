using Api.Common.Bases;
using Application.Features.Roles;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Identity;

[Route("api/roles")]
public sealed class RolesController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Roles.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetRoles(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Roles.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetById.Response>> GetRole(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.Roles.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateRole(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Roles.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateRole(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Roles.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteRole(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);

    [HasPermission(Permissions.Roles.Update)]
    [HttpPut("{id:guid}/permissions")]
    public async Task<ActionResult<BaseResponse>> SetPermissions(
        Guid id,
        SetPermissions.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);
}
