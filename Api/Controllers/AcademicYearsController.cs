using Api.Common.Bases;
using Application.Features.AcademicYears;
using Domain.Common;
using Domain.Modules.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(Roles = Role.Names.Admin)]
[Route("api/admin/academic-years")]
public sealed class AcademicYearsController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetYears(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetYear(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateYear(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateYear(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpPut("{id:guid}/active")]
    public async Task<ActionResult<BaseResponse>> SetActive(Guid id, CancellationToken ct) =>
        await HandleAsync(new SetActive.Command(id), ct);

    [HttpPut("{id:guid}/archive")]
    public async Task<ActionResult<BaseResponse>> Archive(
        Guid id,
        Archive.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);
}
