using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

public sealed class SetRoles(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<SetRoles.Command>
{
    public sealed record Command(Guid Id, IReadOnlyList<string> RoleNames) : IResultRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.RoleNames).NotEmpty().WithMessage("يجب تحديد دور واحد على الأقل.");
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        // Your own roles are how you stay able to undo this: another admin changes them.
        if (command.Id == userContext.UserId)
            return new ValidationError(
                "User.CannotChangeOwnRoles",
                "لا يمكنك تغيير أدوار حسابك الحالي."
            );

        var user = await context
            .Users.Include(x => x.UserRoles)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (user is null)
            return User.Errors.NotFound(command.Id);

        var distinctNames = command.RoleNames.Distinct().ToList();
        var roles = await context.Roles.Where(x => distinctNames.Contains(x.Name)).ToListAsync(ct);

        if (roles.Count != distinctNames.Count)
        {
            var found = roles.Select(x => x.Name).ToHashSet();
            var missing = distinctNames.First(x => !found.Contains(x));
            return Role.Errors.NotFoundByName(missing);
        }

        user.UserRoles.Clear();
        foreach (var role in roles)
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });

        // Changing the role changes what kind of account this is, or the two drift apart again.
        user.UserType = User.TypeForRole(roles[0].Name);

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
