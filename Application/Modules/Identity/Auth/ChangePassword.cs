using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Auth;

public sealed class ChangePassword(
    IAppDbContext context,
    IUserContext userContext,
    IPasswordService passwords
) : IResultRequestHandler<ChangePassword.Command>
{
    public sealed record Command(string CurrentPassword, string NewPassword) : IResultRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
            RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8).MaximumLength(128);
            RuleFor(x => x)
                .Must(x => x.CurrentPassword != x.NewPassword)
                .WithMessage("كلمة المرور الجديدة يجب أن تكون مختلفة عن الحالية.")
                .WithErrorCode($"{nameof(User)}.SamePassword");
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var user = await context.Users.GetByIdAsync<User, Guid>(userContext.UserId, ct);

        if (!user.IsActive)
            return User.Errors.Inactive();

        if (!passwords.VerifyPassword(user, user.PasswordHash, command.CurrentPassword))
            // A wrong current password is a validation failure, not an authentication one:
            // a 401 here reads as an expired session to the client and signs the user out.
            return new ValidationError(
                $"{nameof(User)}.WrongCurrentPassword",
                "كلمة المرور الحالية غير صحيحة."
            );

        user.PasswordHash = passwords.HashPassword(user, command.NewPassword);
        // Every token minted before this one stops being accepted.
        user.TokenVersion++;

        // And every refresh token is revoked: a changed password ends all sessions.
        await context
            .RefreshTokens.Where(r => r.UserId == user.Id && r.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevokedAt, DateTimeOffset.UtcNow), ct);

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
