using Api.Common.Bases;
using Application.Modules.Attendance.Watch;
using Application.Modules.Dashboard.Dashboard;
using Application.Modules.Students.Me;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Me;

/// <summary>
/// The student's own surface: everything a student page reads, and nothing else.
/// </summary>
/// <remarks>
/// One route prefix for one reader. The staff endpoints stay where they are, but a student page
/// has no reason to call them, and this surface is guarded by <see cref="StudentOnly"/> rather
/// than by a permission: an account that holds staff permissions as well as being enrolled must
/// still get the student's answer here, and the staff answer nowhere near a student screen.
///
/// Every handler behind these routes scopes to the caller's own id, so the surface has nothing
/// to leak even if a permission is granted by mistake later.
/// </remarks>
[Route("api/me")]
[Authorize(Policy = StudentOnly.PolicyName)]
public sealed class MeController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet("dashboard")]
    public async Task<ActionResult<GetStudent.Response>> Dashboard(CancellationToken ct) =>
        await HandleAsync(new GetStudent.Query(), ct);

    [HttpGet("agenda")]
    public async Task<ActionResult<List<AgendaBuilder.Row>>> Agenda(
        [FromQuery] GetStudentAgenda.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    /// <summary>Announcements of the caller's own sections, general ones included.</summary>
    [HttpGet("notices")]
    public async Task<ActionResult<List<GetMyNotices.Response>>> Notices(
        [FromQuery] GetMyNotices.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    /// <summary>The week's agenda in one call: seven days from <c>start</c> (today if omitted).</summary>
    [HttpGet("timetable")]
    public async Task<ActionResult<GetMyTimetable.Response>> Timetable(
        [FromQuery] GetMyTimetable.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HttpGet("attendance")]
    public async Task<ActionResult<GetStudentWatch.Response>> Attendance(CancellationToken ct) =>
        await HandleAsync(new GetStudentWatch.Query(), ct);

    [HttpGet("sections")]
    public async Task<ActionResult<List<GetMySections.Response>>> Sections(CancellationToken ct) =>
        await HandleAsync(new GetMySections.Query(), ct);

    [HttpGet("grades")]
    public async Task<ActionResult<List<GetMyGrades.Response>>> Grades(CancellationToken ct) =>
        await HandleAsync(new GetMyGrades.Query(), ct);

    [HttpGet("week-content")]
    public async Task<ActionResult<GetWeekContent.Response>> WeekContent(
        [FromQuery] GetWeekContent.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);
}
