using Api.Common.Bases;
using Application.Modules.Swaps.Requests;
using Domain.Common;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Swaps;

[Route("api/swaps/requests")]
public sealed class SwapRequestsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Swaps.View)]
    [HttpGet("mine")]
    public async Task<ActionResult<List<GetMine.Response>>> Mine(CancellationToken ct) =>
        await HandleAsync(new GetMine.Query(), ct);

    [HasPermission(Permissions.Swaps.View)]
    [HttpGet("options")]
    public async Task<ActionResult<List<GetOptions.Response>>> Options(CancellationToken ct) =>
        await HandleAsync(new GetOptions.Query(), ct);

    [HasPermission(Permissions.Swaps.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> Create(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Swaps.Cancel)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> Cancel(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Cancel.Command(id), ct);
}
