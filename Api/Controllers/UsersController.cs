using Api.Common.Bases;
using Application.Common.Pagination;
using Application.Features.Users;
using Domain.Common;
using Domain.Modules.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(Roles = Role.Names.Admin)]
[Route("api/admin/users")]
public sealed class UsersController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<PagedList<GetAll.Response>>> GetUsers(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetById.Response>> GetUser(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateUser(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateUser(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpPut("{id:guid}/active")]
    public async Task<ActionResult<BaseResponse>> SetActive(
        Guid id,
        SetActive.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpPut("{id:guid}/password")]
    public async Task<ActionResult<BaseResponse>> ResetPassword(
        Guid id,
        ResetPassword.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpPut("{id:guid}/roles")]
    public async Task<ActionResult<BaseResponse>> SetRoles(
        Guid id,
        SetRoles.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);
}
