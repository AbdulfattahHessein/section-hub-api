using Application.Authentication;
using Application.Common.CQRS;
using Application.Common.Pagination;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Notifications;
using Domain.Notifications;

namespace Application.Features.Notifications;

public sealed class GetMy(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetMy.Query, PagedList<GetMy.Response>>
{
    public sealed record Query(string? SearchTerm, bool? IsRead) : PagedRequest<Response>;

    public sealed record Response(
        Guid Id,
        NotificationType Type,
        string Title,
        string Message,
        Guid? RelatedEntityId,
        string? RelatedEntityType,
        string? Route,
        bool IsRead,
        DateTimeOffset CreatedAtUtc
    );

    public async Task<Result<PagedList<Response>>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var userId = userContext.UserId;

        var notifications = await context
            .Notifications.Where(n => n.UserId == userId)
            .ApplyFilters(query)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Select(n => new Response(
                n.Id,
                n.Type,
                n.Title,
                n.Message,
                n.RelatedEntityId,
                n.RelatedEntityType,
                null,
                n.IsRead,
                n.CreatedAtUtc
            ))
            .ToPagedListAsync(query.Page, query.PageSize, ct);

        return notifications;
    }
}

file static class Filter
{
    public static IQueryable<Notification> ApplyFilters(
        this IQueryable<Notification> query,
        GetMy.Query q
    )
    {
        if (q.SearchTerm is not null)
            query = query.SearchBy(q.SearchTerm, x => x.Title, x => x.Message);
        if (q.IsRead.HasValue)
            query = query.Where(x => x.IsRead == q.IsRead.Value);
        return query;
    }
}
