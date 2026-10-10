using Application.Authentication;
using Microsoft.EntityFrameworkCore;

namespace Application.Database.Extensions;

/// <summary>
/// Permission checks against the current user's effective permissions
/// (resolved through roles). Single EXISTS query — nothing is materialized.
/// </summary>
public static class PermissionExtensions
{
    public static Task<bool> HasPermissionAsync(
        this IAppDbContext context,
        IUserContext user,
        string permissionName,
        CancellationToken ct = default
    )
    {
        if (user.IsAdmin)
            return Task.FromResult(true);

        return context
            .UserRoles.Where(x => x.UserId == user.UserId)
            .SelectMany(x => x.Role.RolePermissions)
            .Select(x => x.Permission.Name)
            .AnyAsync(name => name == permissionName, ct);
    }
}
