using Api.Common.Bases;
using Application.Features.Courses;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Academic;

[Route("api/courses")]
public sealed class CoursesController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Courses.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetCourses(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Courses.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetCourse(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.Courses.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateCourse(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Courses.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> UpdateCourse(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Courses.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteCourse(Guid id, CancellationToken ct) =>
        await HandleAsync(new Delete.Command(id), ct);
}
