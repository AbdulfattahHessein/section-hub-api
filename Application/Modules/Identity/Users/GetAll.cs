using Application.Common.CQRS;
using Application.Common.Pagination;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, PagedList<GetAll.Response>>
{
    public sealed record Query(
        string? SearchTerm,
        string? RoleName,
        UserType? UserType,
        bool? IsActive
    ) : PagedRequest<Response>;

    public sealed record Response(
        Guid Id,
        string Name,
        string Email,
        string? UniversityCode,
        bool IsActive,
        UserType UserType,
        IReadOnlyList<string> Roles
    );

    public static System.Linq.Expressions.Expression<Func<User, Response>> Selector =>
        x => new Response(
            x.Id,
            x.Name,
            x.Email,
            x.UniversityCode,
            x.IsActive,
            x.UserType,
            x.UserRoles.Select(r => r.Role.Name).ToList()
        );

    public async Task<Result<PagedList<Response>>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var users = await context
            .Users.ApplyFilters(query)
            .OrderBy(x => x.Name)
            .Select(Selector)
            .ToPagedListAsync(query.Page, query.PageSize, ct);

        return users;
    }
}

file static class Filter
{
    public static IQueryable<User> ApplyFilters(this IQueryable<User> query, GetAll.Query q)
    {
        if (q.SearchTerm is not null)
            query = query.SearchBy(q.SearchTerm, x => x.Name, x => x.Email, x => x.UniversityCode!);

        if (q.RoleName is not null)
            query = query.Where(x => x.UserRoles.Any(r => r.Role.Name == q.RoleName));

        if (q.UserType is not null)
            query = query.Where(x => x.UserType == q.UserType);

        if (q.IsActive.HasValue)
            query = query.Where(x => x.IsActive == q.IsActive.Value);

        return query;
    }
}
