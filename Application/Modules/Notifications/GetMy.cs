using Application.Authentication;
using Application.Common.CQRS;
using Application.Common.Pagination;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Notifications;

namespace Application.Modules.Notifications;

public sealed class GetMy(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetMy.Query, PagedList<GetMy.Response>>
{
    /// <param name="ExcludePinned">
    /// Leave out the unread attendance alerts, which the page shows in a pinned block above the
    /// list: one item in one place, and the page, the range and the rows then count one set.
    /// </param>
    /// <param name="ExcludeLogin">
    /// Leave out sign-in notices, which the page collapses into a single expandable row.
    /// </param>
    public sealed record Query(
        string? SearchTerm,
        bool? IsRead,
        NotificationType? Type,
        bool ExcludePinned = false,
        bool ExcludeLogin = false
    ) : PagedRequest<Response>;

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

        // A notification that cannot be opened is a dead end, so the route is derived from the
        // record it is about: an attendance notification opens that session's sheet, a session
        // notification opens the same sheet. The session id is resolved in SQL, one column, so
        // the page costs a single extra join rather than a query per row.
        var page = await context
            .Notifications.Where(n => n.UserId == userId)
            .ApplyFilters(query)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Select(n => new
            {
                n.Id,
                n.Type,
                n.Title,
                n.Message,
                n.RelatedEntityId,
                n.RelatedEntityType,
                n.IsRead,
                n.CreatedAtUtc,
                SessionId =
                    n.RelatedEntityType == nameof(Domain.Modules.Attendance.AttendanceRecord)
                        ? context
                            .AttendanceRecords.Where(r => r.Id == n.RelatedEntityId)
                            .Select(r => (Guid?)r.ActualSectionSessionId)
                            .FirstOrDefault()
                        : n.RelatedEntityType == nameof(ActualSectionSession)
                            ? n.RelatedEntityId
                            : null,
            })
            .ToPagedListAsync(query.Page, query.PageSize, ct);

        // An absence warning is about a section: the student opens their own section page, where
        // the rate and the sessions behind it are; staff open the flagged list they work from.
        var readerIsStudent = userContext.UserType == UserType.Student;

        var items = page
            .Items.Select(n => new Response(
                n.Id,
                n.Type,
                n.Title,
                n.Message,
                n.RelatedEntityId,
                n.RelatedEntityType,
                n.SessionId is { } sessionId
                    ? $"/attendance/{sessionId}"
                    : n.RelatedEntityType == nameof(Section) && n.RelatedEntityId is { } sectionId
                        ? (
                            readerIsStudent
                                ? $"/my-section/{sectionId}"
                                : $"/sections/{sectionId}"
                        )
                        : null,
                n.IsRead,
                n.CreatedAtUtc
            ))
            .ToList();

        return new PagedList<Response>(items, page.Pagination.TotalCount, query.Page, query.PageSize);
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
        // The list filters by what a notification is about, so a reader can see only the
        // attendance alerts or only the sign-ins.
        if (q.Type.HasValue)
            query = query.Where(x => x.Type == q.Type.Value);
        if (q.ExcludePinned)
            query = query.Where(x => x.Type != NotificationType.Attendance || x.IsRead);
        if (q.ExcludeLogin)
            query = query.Where(x => x.Type != NotificationType.Login);
        return query;
    }
}
