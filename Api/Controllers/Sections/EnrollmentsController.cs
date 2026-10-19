using Api.Common.Bases;
using Application.Modules.Sections.Enrollments;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Sections;

[Route("api/sections/{sectionId:guid}/enrollments")]
public sealed class EnrollmentsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Enrollments.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetRoster.Response>>> GetRoster(
        Guid sectionId,
        CancellationToken ct
    ) => await HandleAsync(new GetRoster.Query(sectionId), ct);

    [HasPermission(Permissions.Enrollments.Create)]
    [HttpPost]
    public async Task<ActionResult<Enroll.Response>> Enroll(
        Guid sectionId,
        Enroll.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { SectionId = sectionId }, ct);

    [HasPermission(Permissions.Enrollments.Create)]
    [HttpPost("import")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<Import.Response>> ImportEnrollments(
        Guid sectionId,
        IFormFile file,
        CancellationToken ct
    )
    {
        byte[] content = [];
        var fileName = file?.FileName ?? string.Empty;
        if (file is not null)
        {
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream, ct);
            content = stream.ToArray();
        }

        return await HandleAsync(new Import.Command(sectionId, content, fileName), ct);
    }

    [HasPermission(Permissions.Enrollments.Create)]
    [HttpGet("import/template")]
    public async Task<ActionResult> DownloadImportTemplate(Guid sectionId, CancellationToken ct)
    {
        var result = await Mediator.Send(new ImportTemplate.Query(), ct);
        if (result.IsFailed)
            return ApiResult(Result.Failure(result.Error));

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HasPermission(Permissions.Enrollments.Delete)]
    [HttpDelete("{studentId:guid}")]
    public async Task<ActionResult> Unenroll(
        Guid sectionId,
        Guid studentId,
        CancellationToken ct
    ) => await HandleNoContentAsync(new Unenroll.Command(sectionId, studentId), ct);
}
