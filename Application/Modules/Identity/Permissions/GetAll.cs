using System.Linq.Expressions;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Permissions;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(string? SearchTerm, string? Resource, string? Action)
        : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required string Name { get; init; }
        public required string DisplayName { get; init; }
        public required string Resource { get; init; }
        public required string Action { get; init; }
    };

    public static Expression<Func<Permission, Response>> Selector =>
        p => new Response
        {
            Id = p.Id,
            Name = p.Name,
            DisplayName = p.DisplayName,
            Resource = p.Resource,
            Action = p.Action,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Permissions.ApplyFilters(query)
            .OrderBy(x => x.Resource)
            .ThenBy(x => x.Name)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<Permission> ApplyFilters(
        this IQueryable<Permission> query,
        GetAll.Query q
    )
    {
        if (q.SearchTerm is not null)
            query = query.SearchBy(q.SearchTerm, x => x.Name, x => x.DisplayName);
        if (q.Resource is not null)
            query = query.Where(x => x.Resource == q.Resource);
        if (q.Action is not null)
            query = query.Where(x => x.Action == q.Action);
        return query;
    }
}
