using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Services.Emails;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Notifications;

public sealed class UpdateMySettings(
    IAppDbContext context,
    IUserContext userContext,
    IEmailService email
)
    : IResultRequestHandler<UpdateMySettings.Command>
{
    public sealed record Command(
        bool NotifySession,
        bool NotifyAttendance,
        bool NotifyCurriculum,
        bool NotifyGrades,
        bool SendInSystem,
        bool SendViaEmail,
        bool SendViaSms,
        string? NotificationEmail = null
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

        // A notification address is optional, but a value that is not an address is a typo
        // that would swallow every notice, so it is refused rather than stored.
        var address = command.NotificationEmail?.Trim();
        if (!string.IsNullOrEmpty(address))
        {
            if (address.Length > 256 || !address.Contains('@', StringComparison.Ordinal))
                return User.Errors.InvalidNotificationEmail();
        }

        // Email is a promise until the deployment can deliver it: an old screen, or a hand-made
        // request, cannot switch on a channel that would never send. The stored value stands.
        var sendViaEmail = email.IsConfigured ? command.SendViaEmail : settings.SendViaEmail;

        settings.Update(
            command.NotifySession,
            command.NotifyAttendance,
            command.NotifyCurriculum,
            command.NotifyGrades,
            command.SendInSystem,
            sendViaEmail,
            command.SendViaSms
        );
        settings.SetNotificationEmail(address);

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
