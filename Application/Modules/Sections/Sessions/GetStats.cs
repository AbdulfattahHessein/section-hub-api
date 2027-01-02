using Application.Authentication;
using Application.Common.Academic;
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
        int UpcomingCount = 0,
        int PendingApprovalCount = 0,
        int HeldCount = 0,
        int RescheduledCount = 0,
        int CancelledCount = 0
    );

    /// <summary>
    /// Counters in the same terms the sessions are shown in: a date that has passed is either
    /// منعقدة (the sheet is signed off) or بانتظار الاعتماد (it is not), never still "مجدول".
    /// Compared by date so a session dated today stays upcoming until tomorrow — the session
    /// chips use the same rule, and a counter that disagreed with the rows it opens would be
    /// worse than no counter.
    /// </summary>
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

        // The faculty's date, the same reading the list and the dashboard take: no screen reads
        // this endpoint today, and an exception left here would be the one that disagreed later.
        var today = FacultyClock.Today(DateTimeOffset.UtcNow);

        var cancelled = await sessions.CountAsync(x => x.Status == SessionStatus.Cancelled, ct);
        var held = await sessions.CountAsync(
            x => x.Status != SessionStatus.Cancelled && x.AttendanceClosedAt != null,
            ct
        );
        var pending = await sessions.CountAsync(
            x =>
                x.Status != SessionStatus.Cancelled
                && x.AttendanceClosedAt == null
                && x.Date < today,
            ct
        );
        var rescheduled = await sessions.CountAsync(
            x =>
                x.Status == SessionStatus.Rescheduled
                && x.AttendanceClosedAt == null
                && x.Date >= today,
            ct
        );

        // Everything left is still ahead of us: scheduled or makeup, date not passed, open.
        var upcoming = total - cancelled - held - pending - rescheduled;

        return new Response(total, upcoming, pending, held, rescheduled, cancelled);
    }
}
