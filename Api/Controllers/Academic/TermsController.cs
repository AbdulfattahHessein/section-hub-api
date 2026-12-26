using Api.Common.Bases;
using Application.Modules.Academic.TermWeeks;
using Application.Modules.Academic.Terms;
using Domain.Common;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Academic;

[Route("api/terms")]
public sealed class TermsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Terms.View)]
    [HttpGet]
    public async Task<ActionResult<List<GetAll.Response>>> GetTerms(
        [FromQuery] GetAll.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Terms.View)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetAll.Response>> GetTerm(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetById.Query(id), ct);

    [HasPermission(Permissions.Terms.Create)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse>> CreateTerm(
        Create.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Terms.Update)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult> UpdateTerm(
        Guid id,
        Update.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command with { Id = id }, ct);

    [HasPermission(Permissions.Terms.Update)]
    [HttpPut("{id:guid}/current")]
    public async Task<ActionResult> SetCurrent(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new SetCurrent.Command(id), ct);

    /// <summary>The term's generated weeks with their type, teaching weeks included.</summary>
    [HasPermission(Permissions.Terms.View)]
    [HttpGet("{id:guid}/weeks")]
    public async Task<ActionResult<List<GetTermWeeks.Response>>> GetWeeks(Guid id, CancellationToken ct) =>
        await HandleAsync(new GetTermWeeks.Query(id), ct);

    /// <summary>Mark one week as teaching, practical exam, theory exam, holiday or review.</summary>
    [HasPermission(Permissions.Terms.Update)]
    [HttpPut("{id:guid}/weeks/{weekNumber:int}")]
    public async Task<ActionResult<Guid>> SetWeekType(
        Guid id,
        int weekNumber,
        [FromBody] SetTermWeekType.Body body,
        CancellationToken ct
    ) => await HandleAsync(new SetTermWeekType.Command(id, weekNumber, body.Type), ct);

    [HasPermission(Permissions.Terms.Delete)]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> DeleteTerm(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new Delete.Command(id), ct);
}
