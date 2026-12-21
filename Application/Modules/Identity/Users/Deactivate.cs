using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

public sealed class Deactivate(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Deactivate.Command>
{
    public sealed record Command(Guid Id) : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var user = await context.Users.GetByIdAsync(command.Id, ct);

        // Locking yourself out is a support ticket at best.
        if (user.Id == userContext.UserId)
            return new ValidationError(
                "User.CannotDeactivateSelf",
                "لا يمكنك تعطيل حسابك الحالي."
            );

        // Locking out the last admin leaves nobody able to activate anyone again.
        var isAdmin = await context.UserRoles.AnyAsync(
            x => x.UserId == user.Id && x.Role.Name == Role.Names.Admin,
            ct
        );
        if (isAdmin)
        {
            var otherActiveAdmins = await context.UserRoles.CountAsync(
                x => x.UserId != user.Id && x.Role.Name == Role.Names.Admin && x.User.IsActive,
                ct
            );
            if (otherActiveAdmins == 0)
                return new ValidationError(
                    "User.LastAdmin",
                    "لا يمكن تعطيل آخر مدير نشط في النظام."
                );
        }

        user.IsActive = false;

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
