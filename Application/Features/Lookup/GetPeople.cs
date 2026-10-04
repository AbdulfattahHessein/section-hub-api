using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Lookup;

public sealed class GetPeople(IAppDbContext context)
    : IResultRequestHandler<GetPeople.Query, List<GetPeople.Option>>
{
    public sealed record Query(
        bool? CanEnroll,
        bool? CanTeach,
        bool? CanLead,
        string? SearchTerm
    ) : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, string Name, string Email, string? UniversityCode);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default)
    {
        return await context
            .Users.ApplyFilters(query)
            .OrderBy(x => x.Name)
            .Take(200)
            .Select(x => new Option(x.Id, x.Name, x.Email, x.UniversityCode))
            .ToListAsync(ct);
    }
}

file static class Filter
{
    public static IQueryable<User> ApplyFilters(this IQueryable<User> q, GetPeople.Query query)
    {
        q = q.Where(x => x.IsActive);

        if (query.CanEnroll == true)
            q = q.Where(x => x.UserRoles.Any(r => r.Role.CanEnroll));

        if (query.CanTeach == true)
            q = q.Where(x => x.UserRoles.Any(r => r.Role.CanTeach));

        if (query.CanLead == true)
            q = q.Where(x => x.UserRoles.Any(r => r.Role.CanLead));

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            q = q.Where(x => x.Name.Contains(term) || x.Email.Contains(term));
        }

        return q;
    }
}
