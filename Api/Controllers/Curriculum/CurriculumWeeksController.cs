using Api.Common.Bases;
using Application.Features.CurriculumWeeks;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Curriculum;

[Route("api/curriculum-weeks")]
public sealed class CurriculumWeeksController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.CurriculumWeeks.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetWeeks(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.CurriculumWeeks.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetWeek(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.CurriculumWeeks.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateWeek(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.CurriculumWeeks.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateWeek(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.CurriculumWeeks.Update)]
    [HttpPut("{id:guid}/publish")]
    public async Task<ActionResult<BaseResponse>> Publish(Guid id, CancellationToken ct) =>
        await HandleAsync(new Publish.Command(id), ct);

    [HasPermission(Permissions.CurriculumWeeks.Update)]
    [HttpPut("{id:guid}/unpublish")]
    public async Task<ActionResult<BaseResponse>> Unpublish(Guid id, CancellationToken ct) =>
        await HandleAsync(new Unpublish.Command(id), ct);

    [HasPermission(Permissions.CurriculumWeeks.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteWeek(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
