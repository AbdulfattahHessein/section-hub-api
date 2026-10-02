using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Users;

public sealed class SetRoles(IAppDbContext context)
    : IResultRequestHandler<SetRoles.Command, BaseResponse>
{
    public sealed record Command(Guid Id, IReadOnlyList<string> RoleNames)
        : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.RoleNames).NotEmpty().WithMessage("يجب تحديد دور واحد على الأقل.");
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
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

        await context.SaveChangesAsync(ct);

        return new BaseResponse(user.Id);
    }
}
