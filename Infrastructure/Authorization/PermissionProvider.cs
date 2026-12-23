using Application.Authentication;
using Application.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Authorization;

/// <summary>
/// Effective-permission resolution for the authorization handler:
/// admin claims bypass the database, everyone else hits a short-lived
/// cache so the three-table join does not rerun on every request.
/// The cache holds the user's whole permission set (one query per user per
/// TTL window), not one entry per permission, so an endpoint that checks
/// several permissions costs a single database round-trip.
/// </summary>
internal sealed class PermissionProvider(
    IAppDbContext dbContext,
    IUserContext userContext,
    IMemoryCache cache
)
{
    private const string KeyPrefix = "permset:";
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

        var permissions = await cache.GetOrCreateAsync(
            $"{KeyPrefix}{userId}",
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
                    .Join(dbContext.Permissions, rp => rp.PermissionId, p => p.Id, (rp, p) => p.Name)
                    .Distinct()
                    .ToListAsync(ct);
            }
        );

        return permissions is not null && permissions.Contains(permissionName);
    }
}
