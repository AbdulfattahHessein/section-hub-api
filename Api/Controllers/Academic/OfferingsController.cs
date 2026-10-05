using Api.Common.Bases;
using Application.Features.Offerings;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Academic;

[Route("api/offerings")]
public sealed class OfferingsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Offerings.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetOfferings(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Offerings.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetOffering(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.Offerings.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateOffering(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Offerings.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateOffering(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Offerings.UpdateScore)]
    [HttpPut("{id:guid}/year-work-max-score")]
    public async Task<ActionResult<BaseResponse>> UpdateYearWorkMaxScore(
        Guid id,
        UpdateYearWorkMaxScore.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Offerings.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteOffering(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
