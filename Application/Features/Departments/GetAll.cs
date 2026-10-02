using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Users;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.Departments;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(string? SearchTerm) : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required string Name { get; init; }
    };

    public static Expression<Func<Department, Response>> Selector =>
        d => new Response { Id = d.Id, Name = d.Name };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Departments.ApplyFilters(query)
            .OrderBy(x => x.Name)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<Department> ApplyFilters(
        this IQueryable<Department> query,
        GetAll.Query q
    )
    {
        if (q.SearchTerm is not null)
            query = query.SearchBy(q.SearchTerm, x => x.Name);
        return query;
    }
}
