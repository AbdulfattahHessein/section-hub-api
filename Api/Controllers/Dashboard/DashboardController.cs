using Api.Common.Bases;
using Application.Features.Dashboard;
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

    // Strictly the caller's own data (same precedent as api/auth/me).
    [Authorize]
    [HttpGet("student")]
    public async Task<ActionResult<GetStudent.Response>> GetStudentDashboard(CancellationToken ct) =>
        await HandleAsync(new GetStudent.Query(), ct);
}
