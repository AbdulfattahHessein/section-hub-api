using Api.Common.Bases;
using Application.Common.Pagination;
using Application.Modules.Identity.Users;
using Domain.Common;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Identity;

[Route("api/users")]
public sealed class UsersController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Users.View)]
    [HttpGet]
    public async Task<ActionResult<PagedList<GetAll.Response>>> GetUsers(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Users.View)]
    [HttpGet("stats")]
    public async Task<ActionResult<GetStats.Response>> GetUsersStats(CancellationToken ct) =>
        await HandleAsync(new GetStats.Query(), ct);

    [HasPermission(Permissions.Users.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetById.Response>> GetUser(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.Users.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateUser(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Users.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult> UpdateUser(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Users.Update)]
    [HttpPut("{id:guid}/activate")]
    public async Task<ActionResult> Activate(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Activate.Command(id), ct);

    [HasPermission(Permissions.Users.Update)]
    [HttpPut("{id:guid}/deactivate")]
    public async Task<ActionResult> Deactivate(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Deactivate.Command(id), ct);

    /// <summary>
    /// Deletes an account and frees its email and university code, so the same person can be
    /// created again. The records it is attached to stay.
    /// </summary>
    [HasPermission(Permissions.Users.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> DeleteUser(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Delete.Command(id), ct);

    [HasPermission(Permissions.Users.Update)]
    [HttpPut("{id:guid}/password")]
    public async Task<ActionResult> ResetPassword(
        Guid id,
        ResetPassword.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Users.Create)]
    [HttpPost("import")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<Import.Response>> ImportUsers(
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

        return await HandleAsync(new Import.Command(content, fileName), ct);
    }

    [HasPermission(Permissions.Users.Create)]
    [HttpPost("import/preview")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<ImportPreview.Response>> PreviewImport(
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

        return await HandleAsync(new ImportPreview.Command(content, fileName), ct);
    }

    [HasPermission(Permissions.Users.Create)]
    [HttpGet("import/template")]
    public async Task<ActionResult> DownloadImportTemplate(CancellationToken ct)
    {
        var result = await Mediator.Send(new ImportTemplate.Query(), ct);
        if (result.IsFailed)
            return ApiResult(Result.Failure(result.Error));

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HasPermission(Permissions.Users.Update)]
    [HttpPut("{id:guid}/roles")]
    public async Task<ActionResult> SetRoles(
        Guid id,
        SetRoles.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command with { Id = id }, ct);
}
