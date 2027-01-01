using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

public sealed class GetById(IAppDbContext context)
    : IResultRequestHandler<GetById.Query, GetById.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<Response>;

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

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var user = await context
            .Users.Where(x => x.Id == query.Id && x.DeletedAtUtc == null)
            .Select(Selector)
            .SingleOrDefaultAsync(ct);

        if (user is null)
            return User.Errors.NotFound(query.Id);

        return user;
    }
}
