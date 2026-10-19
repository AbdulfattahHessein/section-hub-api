using Application.Authentication;
using Application.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Authorization;

/// <summary>
/// Effective-permission resolution for the authorization handler:
/// admin claims bypass the database, everyone else hits a short-lived
/// cache so the three-table join does not rerun on every request.
/// </summary>
internal sealed class PermissionProvider(
    IAppDbContext dbContext,
    IUserContext userContext,
    IMemoryCache cache
)
{
    private const string KeyPrefix = "perm:";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    public async Task<bool> HasPermissionAsync(
        Guid userId,
        string permissionName,
        CancellationToken ct = default
    )
    {
        // Same admin rule as the handler layer (IUserContext.IsAdmin) —
        // claims-based, no database round-trip.
        if (userContext.IsAdmin && userId == userContext.UserId)
            return true;

        return await cache.GetOrCreateAsync(
            $"{KeyPrefix}{userId}:{permissionName}",
            async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheTtl;
                return await dbContext
                    .Users.Where(u => u.Id == userId && u.IsActive)
                    .Join(dbContext.UserRoles, u => u.Id, ur => ur.UserId, (u, ur) => ur)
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
        );
    }
}
