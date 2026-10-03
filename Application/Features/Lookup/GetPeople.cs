using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Lookup;

public sealed class GetPeople(IAppDbContext context)
    : IResultRequestHandler<GetPeople.Query, List<GetPeople.Option>>
{
    public sealed record Query(string RoleName, string? SearchTerm) : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, string Name, string Email, string? UniversityCode);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default)
    {
        if (query.RoleName != Role.Names.TA
            && query.RoleName != Role.Names.Student
            && query.RoleName != Role.Names.LeadInstructor)
            return new ValidationError("Lookup.InvalidRole", "الدور المطلوب غير مدعوم.");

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
        q = q.Where(x => x.IsActive && x.UserRoles.Any(r => r.Role.Name == query.RoleName));

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            q = q.Where(x => x.Name.Contains(term) || x.Email.Contains(term));
        }

        return q;
    }
}
