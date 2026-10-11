using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Dashboard;

/// <summary>
/// Staff home (professors + TAs): my sections and unread notifications.
/// Teaching scope only (staff or lead) — no enrolled-only rows.
/// Session-related info intentionally lives off the dashboard:
/// the official source is the fixed weekly slots, not actual sessions.
/// </summary>
public sealed class GetStaff(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStaff.Query, GetStaff.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record Response(int SectionsCount, int UnreadNotificationsCount);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;

        // Null = unrestricted (admin).
        var scope = context.TeachingSectionIds(userContext);

        var sections = context.Sections.AsQueryable();
        if (scope is not null)
            sections = sections.Where(x => scope.Contains(x.Id));
        var sectionsCount = await sections.CountAsync(ct);

        var unread = await context.Notifications.CountAsync(
            n => n.UserId == me && !n.IsRead,
            ct
        );

        return new Response(sectionsCount, unread);
    }
}
