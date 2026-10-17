using Api.Common.Bases;
using Application.Common.Pagination;
using Application.Features.Venues;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Venues;

[Route("api/venues")]
public sealed class VenuesController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Venues.View)]
    [HttpGet]
    public async Task<ActionResult<PagedList<GetAll.Response>>> GetVenues(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Venues.View)]
    [HttpGet("stats")]
    public async Task<ActionResult<GetStats.Response>> GetVenuesStats(
        [FromQuery] GetStats.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Venues.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetVenue(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.Venues.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateVenue(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Venues.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult> UpdateVenue(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Venues.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> DeleteVenue(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Delete.Command(id), ct);
}
