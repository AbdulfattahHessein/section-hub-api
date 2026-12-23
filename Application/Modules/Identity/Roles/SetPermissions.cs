using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Roles;

public sealed class SetPermissions(IAppDbContext context)
    : IResultRequestHandler<SetPermissions.Command>
{
    public sealed record Command(Guid Id, IReadOnlyList<Guid> PermissionIds) : IResultRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            // A body without permissionIds is a malformed request, not an empty role:
            // saving it would silently strip every permission the role has.
            RuleFor(x => x.PermissionIds).NotNull();
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var role = await context
            .Roles.Include(x => x.RolePermissions)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (role is null)
            return Role.Errors.NotFound(command.Id);

        var distinctIds = command.PermissionIds.Distinct().ToList();        var permissions = await context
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

        return Result.Success();
    }
    }
