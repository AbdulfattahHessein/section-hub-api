using Api.Common.Bases;
using Application.Modules.Curriculum.CurriculumWeeks;
using Domain.Common;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using Microsoft.AspNetCore.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;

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

    /// <summary>The reader's own courses: a student cannot read the faculty's offering list.</summary>
    [Authorize]
    [HttpGet("my-courses")]
    public async Task<ActionResult<List<GetMyCourses.Response>>> GetMyCourses(CancellationToken ct) =>
        await HandleAsync(new GetMyCourses.Query(), ct);

    [HasPermission(Permissions.CurriculumWeeks.View)]
    [HttpGet("stats")]
    public async Task<ActionResult<GetStats.Response>> GetWeeksStats(
        [FromQuery] GetStats.Query query,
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
    public async Task<ActionResult> UpdateWeek(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.CurriculumWeeks.Update)]
    [HttpPut("{id:guid}/publish")]
    public async Task<ActionResult> Publish(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Publish.Command(id), ct);

    [HasPermission(Permissions.CurriculumWeeks.Update)]
    [HttpPut("{id:guid}/unpublish")]
    public async Task<ActionResult> Unpublish(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Unpublish.Command(id), ct);

    [HasPermission(Permissions.CurriculumWeeks.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> DeleteWeek(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Delete.Command(id), ct);
}
