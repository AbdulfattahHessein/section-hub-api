using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Dashboard.Dashboard;

/// <summary>
/// Student agenda for a given day (strictly own data): weekly slots of their
/// enrolled sections, the matched actual session when one exists, and the
/// student's own attendance record on it when already marked.
/// Compact student view — teacher/admin actions intentionally absent.
/// </summary>
public sealed class GetStudentAgenda(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStudentAgenda.Query, List<AgendaBuilder.Row>>
{
    public sealed record Query(DateOnly Date) : IResultRequest<List<AgendaBuilder.Row>>;

    public async Task<Result<List<AgendaBuilder.Row>>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var me = userContext.UserId;
        var scope = context
            .SectionEnrollments.Where(e => e.StudentId == me)
            .Select(e => e.SectionId);

        return await AgendaBuilder.BuildAsync(context, scope, query.Date, me, ct);
    }
}
