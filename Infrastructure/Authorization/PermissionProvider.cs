using Application.Database;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Authorization;

internal sealed class PermissionProvider(IAppDbContext dbContext)
{
    public Task<bool> HasPermissionAsync(
        Guid userId,
        string permissionName,
        CancellationToken ct = default
    )
    {
        return dbContext
            .Users.Where(u => u.Id == userId && u.IsActive)
            .Join(
                dbContext.UserRoles,
                u => u.Id,
                ur => ur.UserId,
                (u, ur) => ur
            )
            .Join(
                dbContext.RolePermissions,
                ur => ur.RoleId,
                rp => rp.RoleId,
                (ur, rp) => rp
            )
            .Join(
                dbContext.Permissions,
                rp => rp.PermissionId,
                p => p.Id,
                (rp, p) => p.Name
            )
            .AnyAsync(name => name == permissionName, ct);
    }
}
