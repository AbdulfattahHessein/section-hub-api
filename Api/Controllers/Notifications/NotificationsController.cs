using Api.Common.Bases;
using Application.Common.Pagination;
using Application.Features.Notifications;
using Domain.Common;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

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
        CancellationToken ct
    ) => await HandleAsync(new GetStats.Query(), ct);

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
}
