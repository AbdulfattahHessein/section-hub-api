using Api.Common.Bases;
using Application.Common.Pagination;
using Application.Modules.Swaps.Proposals;
using Domain.Modules.Identity;
using Domain.Modules.Swaps;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Swaps;

[Route("api/swaps/proposals")]
public sealed class SwapProposalsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Swaps.View)]
    [HttpGet("mine")]
    public async Task<ActionResult<List<GetMine.Response>>> Mine(CancellationToken ct) =>
        await HandleAsync(new GetMine.Query(), ct);

    [HasPermission(Permissions.Swaps.View)]
    [HttpPost("{id:guid}/confirm")]
    public async Task<ActionResult> Confirm(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Confirm.Command(id), ct);

    [HasPermission(Permissions.Swaps.View)]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult> Reject(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Reject.Command(id), ct);

    [HasPermission(Permissions.Swaps.ViewAll)]
    [HttpGet]
    public async Task<ActionResult<PagedList<GetQueue.Response>>> Queue(
        [FromQuery] SwapProposalStatus? status,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        CancellationToken ct
    ) => await HandleAsync(new GetQueue.Query(status) { Page = page, PageSize = pageSize }, ct);

    [HasPermission(Permissions.Swaps.Review)]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult> Approve(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Approve.Command(id), ct);

    [HasPermission(Permissions.Swaps.Review)]
    [HttpPost("{id:guid}/decline")]
    public async Task<ActionResult> Decline(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Decline.Command(id), ct);
}
