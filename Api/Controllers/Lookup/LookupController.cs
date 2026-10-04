using Api.Common.Bases;
using Application.Features.Lookup;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Lookup;

/// <summary>
/// Lightweight scoped dropdown options. Auth-only (no resource permission
/// required); each query applies row-level scoping for the caller.
/// </summary>
[Route("api/lookup")]
public sealed class LookupController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet("offerings")]
    public async Task<ActionResult<List<GetOfferings.Option>>> Offerings(
        [FromQuery] Guid? termId,
        [FromQuery] Guid? academicYearId,
        CancellationToken ct
    ) => await HandleAsync(new GetOfferings.Query(termId, academicYearId), ct);

    [HttpGet("sections")]
    public async Task<ActionResult<List<GetSections.Option>>> Sections(
        [FromQuery] Guid? courseOfferingId,
        CancellationToken ct
    ) => await HandleAsync(new GetSections.Query(courseOfferingId), ct);

    [HttpGet("venues")]
    public async Task<ActionResult<List<GetVenues.Option>>> Venues(CancellationToken ct) =>
        await HandleAsync(new GetVenues.Query(), ct);

    [HttpGet("terms")]
    public async Task<ActionResult<List<GetTerms.Option>>> Terms(CancellationToken ct) =>
        await HandleAsync(new GetTerms.Query(), ct);

    [HttpGet("courses")]
    public async Task<ActionResult<List<GetCourses.Option>>> Courses(CancellationToken ct) =>
        await HandleAsync(new GetCourses.Query(), ct);

    [HttpGet("years")]
    public async Task<ActionResult<List<GetYears.Option>>> Years(CancellationToken ct) =>
        await HandleAsync(new GetYears.Query(), ct);

    [HttpGet("weeks")]
    public async Task<ActionResult<List<GetWeeks.Option>>> Weeks(
        [FromQuery] Guid? courseOfferingId,
        CancellationToken ct
    ) => await HandleAsync(new GetWeeks.Query(courseOfferingId), ct);

    [HttpGet("people")]
    public async Task<ActionResult<List<GetPeople.Option>>> People(
        [FromQuery] bool? canEnroll,
        [FromQuery] bool? canTeach,
        [FromQuery] bool? canLead,
        [FromQuery] string? searchTerm,
        CancellationToken ct
    ) => await HandleAsync(new GetPeople.Query(canEnroll, canTeach, canLead, searchTerm), ct);
}
