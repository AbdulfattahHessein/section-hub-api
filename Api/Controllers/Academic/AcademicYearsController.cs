using Api.Common.Bases;
using Application.Features.AcademicYears;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Academic;

[Route("api/academic-years")]
public sealed class AcademicYearsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.AcademicYears.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetYears(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.AcademicYears.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetYear(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.AcademicYears.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateYear(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.AcademicYears.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateYear(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.AcademicYears.Update)]
    [HttpPut("{id:guid}/active")]
    public async Task<ActionResult<BaseResponse>> SetActive(Guid id, CancellationToken ct) =>
        await HandleAsync(new SetActive.Command(id), ct);

    [HasPermission(Permissions.AcademicYears.Update)]
    [HttpPut("{id:guid}/archive")]
    public async Task<ActionResult<BaseResponse>> Archive(Guid id, CancellationToken ct) =>
        await HandleAsync(new Archive.Command(id), ct);

    [HasPermission(Permissions.AcademicYears.Update)]
    [HttpPut("{id:guid}/unarchive")]
    public async Task<ActionResult<BaseResponse>> Unarchive(Guid id, CancellationToken ct) =>
        await HandleAsync(new Unarchive.Command(id), ct);
}
