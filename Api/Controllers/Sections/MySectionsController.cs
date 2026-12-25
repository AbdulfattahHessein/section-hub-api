using Api.Common.Bases;
using Application.Modules.Sections.Sections;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Sections;

/// <summary>
/// The student's own view of a section they sit in. Deliberately outside the staff permission
/// model: a student has no <c>sections:view</c>, and the section page they need carries none of
/// the staff tools. Enrollment is checked in the handler.
/// </summary>
[Route("api/my-sections")]
public sealed class MySectionsController(IMediator mediator) : ApiController(mediator)
{
    [Authorize]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetMySection.Response>> GetById(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetMySection.Query(id), ct);
}
