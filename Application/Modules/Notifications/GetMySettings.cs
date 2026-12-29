using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Services.Emails;
using Domain.Common;
using Domain.Modules.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Notifications;

public sealed class GetMySettings(
    IAppDbContext context,
    IUserContext userContext,
    IEmailService email
)
    : IResultRequestHandler<GetMySettings.Query, GetMySettings.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record Response(
        bool NotifySession,
        bool NotifyAttendance,
        bool NotifyCurriculum,
        bool NotifyGrades,
        bool SendInSystem,
        bool SendViaEmail,
        bool SendViaSms,
        string? NotificationEmail,
        /// <summary>Whether the deployment can deliver mail at all. The screen is built from it.</summary>
        bool EmailAvailable
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var userId = userContext.UserId;

        // Rows are sparse: a user who never changed anything has no row and gets the defaults.
        var settings =
            await context
                .UserNotificationSettings.AsNoTracking()
                .SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? UserNotificationSettings.CreateDefault(userId);

        return new Response(
            settings.NotifySession,
            settings.NotifyAttendance,
            settings.NotifyCurriculum,
            settings.NotifyGrades,
            settings.SendInSystem,
            settings.SendViaEmail,
            settings.SendViaSms,
            settings.NotificationEmail,
            email.IsConfigured
        );
    }
}
