using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Auth;

public sealed class Login(
    IAppDbContext context,
    IPasswordService passwords,
    ITokenProvider tokenProvider,
    ICookieService cookieService
) : IResultRequestHandler<Login.Command, Login.Response>
{
    public sealed record Command(string Email, string Password) : IResultRequest<Response>;

    public sealed record Response(
        Guid Id,
        string Name,
        string Email,
        UserType UserType,
        IReadOnlyList<string> Roles
    );

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
            RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
        }
    }

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        var email = command.Email.Trim().ToLowerInvariant();

        var user = await context
            .Users.Include(x => x.UserRoles)
                .ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Email == email, ct);

        if (user is null)
            return User.Errors.InvalidCredentials();

        if (!user.IsActive)
            return User.Errors.Inactive();

        if (!passwords.VerifyPassword(user, user.PasswordHash, command.Password))
            return User.Errors.InvalidCredentials();

        var roles = user.UserRoles.Select(x => x.Role.Name).ToList().AsReadOnly();

        var token = tokenProvider.Generate(user, roles);
        cookieService.SaveToken(token, tokenProvider.GetExpiresAt());

        return new Response(user.Id, user.Name, user.Email, user.UserType, roles);
    }
}
