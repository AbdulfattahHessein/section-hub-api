using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sessions;

public sealed class GetStats(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    public sealed record Query(Guid? SectionId) : IResultRequest<Response>;

    public sealed record Response(
        int Total = 0,
        int ScheduledCount = 0,
        int RescheduledCount = 0,
        int CancelledCount = 0,
        int MakeupCount = 0,
        int CompletedCount = 0
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var sessions = context.ActualSectionSessions.AsQueryable();

        if (query.SectionId.HasValue)
            sessions = sessions.Where(x => x.SectionId == query.SectionId.Value);

        // Same relation scope as GetAll: sections I belong to — no role names.
        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null)
            sessions = sessions.Where(x => scope.Contains(x.SectionId));

        var total = await sessions.CountAsync(ct);

        if (total == 0)
            return new Response();

        var statusCountsDic = await sessions
            .GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        return new Response(
            total,
            statusCountsDic.GetValueOrDefault(SessionStatus.Scheduled),
            statusCountsDic.GetValueOrDefault(SessionStatus.Rescheduled),
            statusCountsDic.GetValueOrDefault(SessionStatus.Cancelled),
            statusCountsDic.GetValueOrDefault(SessionStatus.Makeup),
            statusCountsDic.GetValueOrDefault(SessionStatus.Completed)
        );
    }
}
