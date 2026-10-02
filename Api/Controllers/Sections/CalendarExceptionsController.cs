using Api.Common.Bases;
using Application.Features.CalendarExceptions;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Sections;

[Route("api/calendar-exceptions")]
public sealed class CalendarExceptionsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.CalendarExceptions.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetExceptions(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.CalendarExceptions.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetException(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.CalendarExceptions.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateException(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.CalendarExceptions.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BaseResponse>> DeleteException(
        Guid id,
        CancellationToken ct
    ) => await HandleAsync(new Delete.Command(id), ct);
}
