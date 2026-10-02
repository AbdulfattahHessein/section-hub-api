using Application.Database;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Authorization;

internal sealed class PermissionProvider(IAppDbContext dbContext)
{
    public Task<bool> HasPermissionAsync(Guid userId, string permissionName)
    {
        return Task.FromResult(true);
    }
}
