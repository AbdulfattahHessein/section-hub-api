using Api.Common.Bases;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using LookupFeatures = Application.Features.Lookup;

namespace Api.Controllers.Lookup;

/// <summary>
/// Lightweight scoped dropdown options. Auth-only (no resource permission
/// required); each query applies row-level scoping for the caller.
/// </summary>
[Route("api/lookup")]
public sealed class LookupController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet("offerings")]
    public async Task<ActionResult<List<LookupFeatures.Offerings.Option>>> Offerings(
        [FromQuery] Guid? termId,
        [FromQuery] Guid? academicYearId,
        CancellationToken ct
    ) => await HandleAsync(new LookupFeatures.Offerings.Query(termId, academicYearId), ct);

    [HttpGet("sections")]
    public async Task<ActionResult<List<LookupFeatures.Sections.Option>>> Sections(
        [FromQuery] Guid? courseOfferingId,
        CancellationToken ct
    ) => await HandleAsync(new LookupFeatures.Sections.Query(courseOfferingId), ct);

    [HttpGet("venues")]
    public async Task<ActionResult<List<LookupFeatures.Venues.Option>>> Venues(CancellationToken ct) =>
        await HandleAsync(new LookupFeatures.Venues.Query(), ct);

    [HttpGet("terms")]
    public async Task<ActionResult<List<LookupFeatures.Terms.Option>>> Terms(CancellationToken ct) =>
        await HandleAsync(new LookupFeatures.Terms.Query(), ct);

    [HttpGet("courses")]
    public async Task<ActionResult<List<LookupFeatures.Courses.Option>>> Courses(CancellationToken ct) =>
        await HandleAsync(new LookupFeatures.Courses.Query(), ct);

    [HttpGet("years")]
    public async Task<ActionResult<List<LookupFeatures.Years.Option>>> Years(CancellationToken ct) =>
        await HandleAsync(new LookupFeatures.Years.Query(), ct);

    [HttpGet("weeks")]
    public async Task<ActionResult<List<LookupFeatures.Weeks.Option>>> Weeks(
        [FromQuery] Guid? courseOfferingId,
        CancellationToken ct
    ) => await HandleAsync(new LookupFeatures.Weeks.Query(courseOfferingId), ct);

    [HttpGet("people")]
    public async Task<ActionResult<List<LookupFeatures.People.Option>>> People(
        [FromQuery] string roleName,
        [FromQuery] string? searchTerm,
        CancellationToken ct
    ) => await HandleAsync(new LookupFeatures.People.Query(roleName, searchTerm), ct);
}
