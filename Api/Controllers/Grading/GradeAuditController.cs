using Api.Common.Bases;
using Application.Modules.Grading.GradeChanges;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Grading;

/// <summary>
/// The history of grade writes. Read-only by design: the trail is written by the persistence
/// interceptor on every change, never by a caller, so nothing here can be edited into place.
/// </summary>
[Route("api/gradebook/audit")]
public sealed class GradeAuditController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.GradeRecords.View)]
    [HttpGet]
    public async Task<ActionResult<GradeChangePage>> Get(
        [FromQuery] Guid? offeringId,
        [FromQuery] Guid? studentId,
        [FromQuery] Guid? itemId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default
    ) =>
        await HandleAsync(
            new GetGradeChanges.Query(offeringId, studentId, itemId, from, to, page, pageSize),
            ct
        );
}
