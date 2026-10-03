using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.Roles;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(string? SearchTerm) : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required string Name { get; init; }
        public string? Description { get; init; }
        public bool CanEnroll { get; init; }
        public bool CanTeach { get; init; }
        public bool CanLead { get; init; }
        public int UsersCount { get; init; }
        public int PermissionsCount { get; init; }
    };

    public static Expression<Func<Role, Response>> Selector =>
        r => new Response
        {
            Id = r.Id,
            Name = r.Name,
            Description = r.Description,
            CanEnroll = r.CanEnroll,
            CanTeach = r.CanTeach,
            CanLead = r.CanLead,
            UsersCount = r.UserRoles.Count,
            PermissionsCount = r.RolePermissions.Count,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Roles.ApplyFilters(query)
            .OrderBy(x => x.Name)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<Role> ApplyFilters(this IQueryable<Role> query, GetAll.Query q)
    {
        if (q.SearchTerm is not null)
            query = query.SearchBy(q.SearchTerm, x => x.Name, x => x.Description!);
        return query;
    }
}
