using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Auth;

public sealed class GetMe(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetMe.Query, GetMe.Response>
{
    public sealed record Query : IResultRequest<Response>;

    public sealed record UserDto(
        Guid Id,
        string Name,
        string Email,
        string? UniversityCode,
        bool IsActive,
        UserType UserType,
        IReadOnlyList<string> Roles
    );

    public sealed record Response(UserDto? User);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        // Projection of the DTO itself: no tracked entities, no Include graph —
        // /me runs on every cold start, so it should stay a single narrow query.
        var user = await context
            .Users.AsNoTracking()
            .Where(x => x.Id == userContext.UserId)
            .Select(x => new UserDto(
                x.Id,
                x.Name,
                x.Email,
                x.UniversityCode,
                x.IsActive,
                x.UserType,
                x.UserRoles.Select(ur => ur.Role.Name).ToList()
            ))
            .SingleOrDefaultAsync(ct);

        return new Response(user);
    }
}
