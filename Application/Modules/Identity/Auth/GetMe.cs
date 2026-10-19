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
        var user = await context
            .Users.Include(x => x.UserRoles)
                .ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == userContext.UserId, ct);

        if (user is null)
            return new Response(null);

        return new Response(
            new UserDto(
                user.Id,
                user.Name,
                user.Email,
                user.UniversityCode,
                user.IsActive,
                user.UserType,
                user.UserRoles.Select(x => x.Role.Name).ToList().AsReadOnly()
            )
        );
    }
}
