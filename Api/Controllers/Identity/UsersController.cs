using Api.Common.Bases;
using Application.Common.Pagination;
using Application.Features.Users;
using Domain.Common;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Identity;

[Route("api/users")]
public sealed class UsersController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Users.View)]
    [HttpGet]
    public async Task<ActionResult<PagedList<GetAll.Response>>> GetUsers(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Users.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetById.Response>> GetUser(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.Users.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateUser(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Users.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateUser(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Users.Update)]
    [HttpPut("{id:guid}/activate")]
    public async Task<ActionResult<BaseResponse>> Activate(Guid id, CancellationToken ct) =>
        await HandleAsync(new Activate.Command(id), ct);

    [HasPermission(Permissions.Users.Update)]
    [HttpPut("{id:guid}/deactivate")]
    public async Task<ActionResult<BaseResponse>> Deactivate(Guid id, CancellationToken ct) =>
        await HandleAsync(new Deactivate.Command(id), ct);

    [HasPermission(Permissions.Users.Update)]
    [HttpPut("{id:guid}/password")]
    public async Task<ActionResult<BaseResponse>> ResetPassword(
        Guid id,
        ResetPassword.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Users.Update)]
    [HttpPut("{id:guid}/roles")]
    public async Task<ActionResult<BaseResponse>> SetRoles(
        Guid id,
        SetRoles.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);
}
