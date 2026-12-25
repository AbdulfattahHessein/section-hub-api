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
    /// <summary>
    /// Its own permission, so a role can be given or stripped of the history without a code
    /// change. The row-level scope lives in the handler: an administrator sees everything, a
    /// member of staff sees the sections they teach, and anyone else sees only their own rows.
    /// </summary>
    /// <summary>Writes the previous value back as a new change; nothing is deleted.</summary>
    [HasPermission(Permissions.GradeRecords.Update)]
    [HttpPost("{gradeRecordId:guid}/revert")]
    public async Task<ActionResult<RevertGradeChange.Response>> Revert(
        Guid gradeRecordId,
        [FromBody] RevertGradeChange.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { GradeRecordId = gradeRecordId }, ct);

    [HasPermission(Permissions.GradeAudit.View)]
    [HttpGet]
    public async Task<ActionResult<GradeChangePage>> Get(
        [FromQuery] Guid? offeringId,
        [FromQuery] Guid? studentId,
        [FromQuery] Guid? itemId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] Guid? changedBy,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default
    ) =>
        await HandleAsync(
            new GetGradeChanges.Query(
                offeringId,
                studentId,
                itemId,
                from,
                to,
                changedBy,
                page,
                pageSize
            ),
            ct
        );
}
