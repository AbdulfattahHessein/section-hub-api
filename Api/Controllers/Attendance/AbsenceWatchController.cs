using Api.Common.Bases;
using Application.Modules.Attendance.Watch;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Attendance;

/// <summary>
/// The absence line, read from both sides: a student's own standing per section, and the
/// students who crossed it in the sections the caller teaches.
/// </summary>
[Route("api/attendance/absence-watch")]
public sealed class AbsenceWatchController(IMediator mediator) : ApiController(mediator)
{
    /// <summary>Strictly the caller's own attendance — same precedent as api/dashboard/student.</summary>
    [Authorize]
    [HttpGet]
    public async Task<ActionResult<GetStudentWatch.Response>> GetMine(CancellationToken ct) =>
        await HandleAsync(new GetStudentWatch.Query(), ct);

    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("students")]
    public async Task<ActionResult<GetFlaggedStudents.Response>> GetFlagged(CancellationToken ct) =>
        await HandleAsync(new GetFlaggedStudents.Query(), ct);
}
