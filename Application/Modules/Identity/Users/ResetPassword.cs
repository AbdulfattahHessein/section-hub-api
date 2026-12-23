using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

public sealed class ResetPassword(IAppDbContext context, IPasswordService passwords)
    : IResultRequestHandler<ResetPassword.Command>
{
    public sealed record Command(Guid Id, string NewPassword) : IResultRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8).MaximumLength(128);
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var user = await context.Users.GetByIdAsync(command.Id, ct);

        user.PasswordHash = passwords.HashPassword(user, command.NewPassword);
        // A reset is also how an admin ends a compromised session: revoke every token.
        user.TokenVersion++;

        // And it clears any lockout from failed attempts.
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;

        await context
            .RefreshTokens.Where(r => r.UserId == user.Id && r.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevokedAt, DateTimeOffset.UtcNow), ct);

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
