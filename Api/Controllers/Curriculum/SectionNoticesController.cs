using Api.Common.Bases;
using Application.Features.SectionNotices;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Curriculum;

[Route("api/section-notices")]
public sealed class SectionNoticesController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.SectionNotices.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetNotices(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.SectionNotices.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetNotice(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.SectionNotices.Create)]
    [HttpPost]
    public async Task<ActionResult<Create.Response>> CreateNotice(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.SectionNotices.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateNotice(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.SectionNotices.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteNotice(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
