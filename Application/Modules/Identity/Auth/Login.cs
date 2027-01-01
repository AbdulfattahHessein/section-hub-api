using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Notifications;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Auth;

public sealed class Login(
    IAppDbContext context,
    IPasswordService passwords,
    ITokenProvider tokenProvider,
    ICookieService cookieService,
    INotificationDispatcher notifications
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

    /// <summary>Failures before the account is locked.</summary>
    private const int MaxFailedAttempts = 5;

    /// <summary>How long the lock lasts.</summary>
    private const int LockoutMinutes = 15;

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        var email = command.Email.Trim().ToLowerInvariant();
        var now = DateTimeOffset.UtcNow;

        var user = await context
            .Users.Include(x => x.UserRoles)
                .ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Email == email, ct);

        if (user is null)
        {
            // The address a deleted account used to hold still answers, and says what happened:
            // "wrong password" would send the person round in circles forever.
            var wasDeleted = await context.Users.AsNoTracking()
                .AnyAsync(x => x.OriginalEmail == email && x.DeletedAtUtc != null, ct);
            return wasDeleted ? User.Errors.Deleted() : User.Errors.InvalidCredentials();
        }

        if (user.DeletedAtUtc is not null)
            return User.Errors.Deleted();

        if (!user.IsActive)
            return User.Errors.Inactive();

        // Too many failures: refuse before even checking the password.
        if (user.LockoutEnd is { } lockoutEnd && lockoutEnd > now)
            return User.Errors.LockedOut(lockoutEnd);

        if (!passwords.VerifyPassword(user, user.PasswordHash, command.Password))
        {
            user.AccessFailedCount++;

            if (user.AccessFailedCount >= MaxFailedAttempts)
            {
                user.AccessFailedCount = 0;
                user.LockoutEnd = now.AddMinutes(LockoutMinutes);
            }

            await context.SaveChangesAsync(ct);
            return User.Errors.InvalidCredentials();
        }

        // A successful login clears the previous failures.
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;

        var roles = user.UserRoles.Select(x => x.Role.Name).ToList().AsReadOnly();

        var token = tokenProvider.Generate(user, roles);
        cookieService.SaveToken(token, tokenProvider.GetExpiresAt());

        // The short access token is renewed from this rotating one.
        var refresh = tokenProvider.GenerateRefresh();
        context.RefreshTokens.Add(
            new RefreshToken
            {
                UserId = user.Id,
                TokenHash = refresh.Hash,
                ExpiresAt = refresh.ExpiresAt,
            }
        );
        cookieService.SaveRefresh(refresh.Token, refresh.ExpiresAt);

        // Acknowledge the successful login. The intent goes into this request's unit of work
        // and is committed with it; the outbox pump delivers it afterwards, at least once.
        await notifications.NotifyAsync(
            user.Id,
            NotificationType.Login,
            "تسجيل دخول جديد",
            "تم تسجيل الدخول إلى حسابك بنجاح.",
            ct: ct
        );

        await context.SaveChangesAsync(ct);

        return new Response(user.Id, user.Name, user.Email, user.UserType, roles);
    }
}
