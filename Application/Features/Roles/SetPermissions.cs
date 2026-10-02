using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Roles;

public sealed class SetPermissions(IAppDbContext context)
    : IResultRequestHandler<SetPermissions.Command, BaseResponse>
{
    public sealed record Command(Guid Id, IReadOnlyList<Guid> PermissionIds)
        : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var role = await context
            .Roles.Include(x => x.RolePermissions)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (role is null)
            return Role.Errors.NotFound(command.Id);

        var distinctIds = command.PermissionIds.Distinct().ToList();
        var permissions = await context
            .Permissions.Where(x => distinctIds.Contains(x.Id))
            .Select(x => x.Id)
            .ToListAsync(ct);

        if (permissions.Count != distinctIds.Count)
        {
            var found = permissions.ToHashSet();
            var missing = distinctIds.First(x => !found.Contains(x));
            return Permission.Errors.NotFound(missing);
        }

        role.RolePermissions.Clear();
        foreach (var permissionId in distinctIds)
            role.RolePermissions.Add(
                new RolePermission { RoleId = role.Id, PermissionId = permissionId }
            );

        await context.SaveChangesAsync(ct);

        return new BaseResponse(role.Id);
    }
}
