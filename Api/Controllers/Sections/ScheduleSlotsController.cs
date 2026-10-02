using Api.Common.Bases;
using Application.Features.ScheduleSlots;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Sections;

[Route("api/schedule-slots")]
public sealed class ScheduleSlotsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.ScheduleSlots.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetSlots(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.ScheduleSlots.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetSlot(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.ScheduleSlots.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateSlot(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.ScheduleSlots.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateSlot(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.ScheduleSlots.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteSlot(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
