using Api.Common.Bases;
using Application.Features.Departments;
using Domain.Common;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Route("api/admin/departments")]
public sealed class DepartmentsController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetDepartments(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetById.Response>> GetDepartment(
        Guid id,
        CancellationToken ct
    ) => await HandleAsync(new GetById.Query(id), ct);

    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateDepartment(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateDepartment(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteDepartment(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
