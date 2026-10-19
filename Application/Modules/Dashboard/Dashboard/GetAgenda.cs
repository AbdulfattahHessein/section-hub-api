using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Dashboard.Dashboard;

/// <summary>
/// Agenda for a staff member (TA/professor) on a given day: weekly slots of the
/// sections they teach/lead, plus any actual session already created for that
/// date (used to show "start session" vs "take attendance" actions).
/// Week numbers resolve to term-start weeks server-side so creation stays one click.
/// See AgendaBuilder for the shared assembly logic.
/// </summary>
public sealed class GetAgenda(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAgenda.Query, List<AgendaBuilder.Row>>
{
    public sealed record Query(DateOnly Date) : IResultRequest<List<AgendaBuilder.Row>>;

    public async Task<Result<List<AgendaBuilder.Row>>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        // Null = unrestricted (admin): any section with a slot on that day.
        var scope = context.TeachingSectionIds(userContext);

        return await AgendaBuilder.BuildAsync(context, scope, query.Date, null, ct);
    }
}
