using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Notifications;

public sealed class UpdateMySettings(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<UpdateMySettings.Command>
{
    public sealed record Command(
        bool NotifySession,
        bool NotifyAttendance,
        bool NotifyCurriculum,
        bool NotifyGrades,
        bool SendInSystem,
        bool SendViaEmail,
        bool SendViaSms
    ) : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var userId = userContext.UserId;

        // Upsert: the first change is what creates the row, so nothing has to seed one.
        var settings = await context.UserNotificationSettings.SingleOrDefaultAsync(
            x => x.UserId == userId,
            ct
        );

        if (settings is null)
        {
            settings = UserNotificationSettings.CreateDefault(userId);
            context.UserNotificationSettings.Add(settings);
        }

        settings.Update(
            command.NotifySession,
            command.NotifyAttendance,
            command.NotifyCurriculum,
            command.NotifyGrades,
            command.SendInSystem,
            command.SendViaEmail,
            command.SendViaSms
        );

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
