using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Notifications;

public sealed class GetStats(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    /// <summary>The same exclusions the list uses, so a tile and the rows below it count one set.</summary>
    public sealed record Query(bool ExcludePinned = false, bool ExcludeLogin = false)
        : IResultRequest<Response>;

    public sealed record Response(int Total = 0, int UnreadCount = 0, int ReadCount = 0);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var userId = userContext.UserId;

        var mine = context.Notifications.Where(n => n.UserId == userId);
        if (query.ExcludePinned)
            mine = mine.Where(n => n.Type != NotificationType.Attendance || n.IsRead);
        if (query.ExcludeLogin)
            mine = mine.Where(n => n.Type != NotificationType.Login);

        var total = await mine.CountAsync(ct);

        if (total == 0)
            return new Response();

        // Same rule as the badge: a login notice never counts as something waiting for the
        // reader, so the tile and the bell cannot disagree.
        var unread = await mine.CountAsync(n => !n.IsRead && n.Type != NotificationType.Login, ct);

        return new Response(total, unread, total - unread);
    }
}
