using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Lookup.Lookup;

public sealed class GetPeople(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetPeople.Query, List<GetPeople.Option>>
{
    public sealed record Query(UserType? UserType, string? SearchTerm)
        : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, string Name, string Email, string? UniversityCode);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default)
    {
        // A directory is a staff tool: every screen that calls it — staffing a section, enrolling
        // a student, handing a session to a substitute — belongs to staff. A student holds no
        // permission that needs it, and the whole student body's names, emails and university
        // codes are exactly what an open directory would hand out in bulk.
        if (
            !userContext.IsAdmin
            && userContext.UserType is not (UserType.Professor or UserType.TeachingAssistant)
        )
            return User.Errors.Forbidden();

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
        q = q.Where(x => x.IsActive && x.DeletedAtUtc == null);

        if (query.UserType is not null)
            q = q.Where(x => x.UserType == query.UserType);

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            q = q.Where(x =>
                x.Name.Contains(term)
                || x.Email.Contains(term)
                || (x.UniversityCode != null && x.UniversityCode.Contains(term))
            );
        }

        return q;
    }
}
