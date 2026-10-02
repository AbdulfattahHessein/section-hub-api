using Api.Common.Bases;
using Application.Features.CurriculumWeeks;
using Domain.Common;
using Domain.Modules.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(Roles = $"{Role.Names.Admin},{Role.Names.LeadInstructor}")]
[Route("api/curriculum-weeks")]
public sealed class CurriculumWeeksController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetWeeks(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetWeek(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateWeek(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateWeek(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpPut("{id:guid}/publish")]
    public async Task<ActionResult<BaseResponse>> Publish(
        Guid id,
        Publish.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteWeek(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
