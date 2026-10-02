using Api.Common.Bases;
using Application.Features.Permissions;
using Domain.Common;
using Domain.Modules.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(Roles = Role.Names.Admin)]
[Route("api/admin/permissions")]
public sealed class PermissionsController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetPermissions(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetPermission(
        Guid id,
        CancellationToken ct
    ) => await HandleAsync(new GetById.Query(id), ct);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdatePermission(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);
}
