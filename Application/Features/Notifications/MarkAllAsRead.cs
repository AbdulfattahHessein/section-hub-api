using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Notifications;

public sealed class MarkAllAsRead(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<MarkAllAsRead.Command>
{
    public sealed record Command() : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var userId = userContext.UserId;

        await context
            .Notifications.Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);

        return Result.Success();
    }
}
