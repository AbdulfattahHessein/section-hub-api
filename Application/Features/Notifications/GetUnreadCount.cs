using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Notifications;

public sealed class GetUnreadCount(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetUnreadCount.Query, int>
{
    public sealed record Query() : IResultRequest<int>;

    public async Task<Result<int>> Handle(Query query, CancellationToken ct = default)
    {
        var userId = userContext.UserId;

        var count = await context.Notifications.CountAsync(
            n => n.UserId == userId && !n.IsRead,
            ct
        );

        return count;
    }
}
