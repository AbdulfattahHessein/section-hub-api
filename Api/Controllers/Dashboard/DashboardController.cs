using Api.Common.Bases;
using Application.Modules.Dashboard.Dashboard;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Dashboard;

[Route("api/dashboard")]
public sealed class DashboardController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Sections.View)]
    [HttpGet("staff")]
    public async Task<ActionResult<GetStaff.Response>> GetStaffDashboard(CancellationToken ct) =>
        await HandleAsync(new GetStaff.Query(), ct);

    [HasPermission(Permissions.Sections.View)]
    [HttpGet("agenda")]
    public async Task<ActionResult<List<AgendaBuilder.Row>>> GetAgenda(
        [FromQuery] GetAgenda.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    // Strictly the caller's own data (same precedent as api/auth/me).
    [Authorize]
    [HttpGet("student")]
    public async Task<ActionResult<GetStudent.Response>> GetStudentDashboard(
        CancellationToken ct
    ) => await HandleAsync(new GetStudent.Query(), ct);

    [Authorize]
    [HttpGet("student/agenda")]
    public async Task<ActionResult<List<AgendaBuilder.Row>>> GetStudentAgenda(
        [FromQuery] GetStudentAgenda.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    // Agenda-row expansion (teacher or enrolled student — validated in handler).
    [Authorize]
    [HttpGet("week-content")]
    public async Task<ActionResult<GetWeekContent.Response>> GetWeekContent(
        [FromQuery] GetWeekContent.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);
}
