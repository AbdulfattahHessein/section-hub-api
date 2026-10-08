using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Notifications;

public sealed class MarkAsRead(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<MarkAsRead.Command, BaseResponse>
{
    public sealed record Command(Guid NotificationId) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var userId = userContext.UserId;

        var notification = await context.Notifications.FirstOrDefaultAsync(
            n => n.Id == command.NotificationId && n.UserId == userId,
            ct
        );

        if (notification is null)
        {
            return Notification.Errors.NotFound(command.NotificationId);
        }

        notification.MarkAsRead();
        await context.SaveChangesAsync(ct);

        return new BaseResponse(notification.Id);
    }
}
