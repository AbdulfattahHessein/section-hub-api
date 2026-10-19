using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Permissions;

/// <summary>
/// Effective permission names (resource:action) of the current user,
/// resolved through their roles. Used by the frontend to show/hide UI.
/// </summary>
public sealed class Mine(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Mine.Query, List<string>>
{
    public sealed record Query : IResultRequest<List<string>>;

    public async Task<Result<List<string>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .UserRoles.Where(x => x.UserId == userContext.UserId)
            .SelectMany(x => x.Role.RolePermissions)
            .Select(x => x.Permission.Name)
            .Distinct()
            .ToListAsync(ct);
}
