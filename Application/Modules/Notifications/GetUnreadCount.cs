using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Notifications;

public sealed class GetUnreadCount(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetUnreadCount.Query, GetUnreadCount.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record Response(int Count) : IResultRequest<int>;

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var userId = userContext.UserId;

        // A sign-in notice is a record, not a request: counting them made a badge of 30 where the
        // two items that ask the reader to do something were buried under twenty-eight of them.
        var count = await context.Notifications.CountAsync(
            n => n.UserId == userId && !n.IsRead && n.Type != NotificationType.Login,
            ct
        );

        return new Response(count);
    }
}
