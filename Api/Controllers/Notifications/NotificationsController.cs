using Api.Common.Bases;
using Application.Common.Pagination;
using Application.Modules.Notifications;
using Domain.Common;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Notifications;

[Route("api/notifications")]
public sealed class NotificationsController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Notifications.View)]
    [HttpGet]
    public async Task<ActionResult<PagedList<GetMy.Response>>> GetMyNotifications(
        [FromQuery] GetMy.Query query
    ) => await HandleAsync(query);

    [HasPermission(Permissions.Notifications.View)]
    [HttpGet("stats")]
    public async Task<ActionResult<GetStats.Response>> GetMyNotificationsStats(
        [FromQuery] GetStats.Query query,
        CancellationToken ct
    ) => await HandleAsync(query, ct);

    [HasPermission(Permissions.Notifications.View)]
    [HttpGet("unread-count")]
    public async Task<ActionResult<GetUnreadCount.Response>> GetUnreadCount() =>
        await HandleAsync(new GetUnreadCount.Query());

    [HasPermission(Permissions.Notifications.Update)]
    [HttpPut("{notificationId:guid}/read")]
    public async Task<ActionResult> MarkAsRead(Guid notificationId) =>
        await HandleNoContentAsync(new MarkAsRead.Command(notificationId));

    [HasPermission(Permissions.Notifications.Update)]
    [HttpPut("read-all")]
    public async Task<ActionResult> MarkAllAsRead() =>
        await HandleNoContentAsync(new MarkAllAsRead.Command());

    [HasPermission(Permissions.Notifications.View)]
    [HttpGet("settings")]
    public async Task<ActionResult<GetMySettings.Response>> GetMySettings(CancellationToken ct) =>
        await HandleAsync(new GetMySettings.Query(), ct);

    [HasPermission(Permissions.Notifications.Update)]
    [HttpPut("settings")]
    public async Task<ActionResult> UpdateMySettings(
        UpdateMySettings.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command, ct);
}
