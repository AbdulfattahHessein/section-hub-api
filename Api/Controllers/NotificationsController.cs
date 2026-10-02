using Api.Common.Bases;
using Application.Common.Pagination;
using Application.Features.Notifications;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize]
[Route("api/notifications")]
public sealed class NotificationsController(IMediator mediator) : ApiController(mediator)
{
    [HttpGet]
    public async Task<ActionResult<PagedList<GetMy.Response>>> GetMyNotifications(
        [FromQuery] GetMy.Query query
    ) => await HandleAsync(query);

    [HttpGet("unread-count")]
    public async Task<ActionResult<int>> GetUnreadCount() =>
        await HandleAsync(new GetUnreadCount.Query());

    [HttpPut("{notificationId:guid}/read")]
    public async Task<ActionResult> MarkAsRead(Guid notificationId) =>
        await HandleAsync(new MarkAsRead.Command(notificationId));

    [HttpPut("read-all")]
    public async Task<ActionResult> MarkAllAsRead() =>
        await HandleAsync(new MarkAllAsRead.Command());
}
