using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Notifications;

public sealed class GetStats(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record Response(int Total = 0, int UnreadCount = 0, int ReadCount = 0);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var userId = userContext.UserId;

        var total = await context.Notifications.CountAsync(n => n.UserId == userId, ct);

        if (total == 0)
            return new Response();

        var unread = await context.Notifications.CountAsync(
            n => n.UserId == userId && !n.IsRead,
            ct
        );

        return new Response(total, unread, total - unread);
    }
}
