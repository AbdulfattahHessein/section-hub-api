using System.Security.Claims;
using Domain.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Database.Interceptors;

// The current user is read from the ambient HttpContext (a singleton accessor)
// rather than resolved from the DbContext's services: pooled contexts are built
// once from the root provider, where scoped services cannot be consumed.
internal sealed class UpdateAuditableInterceptor(IHttpContextAccessor httpContextAccessor)
    : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not null)
        {
            UpdateAuditableEntities(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void UpdateAuditableEntities(DbContext context)
    {
        DateTimeOffset utcNow = DateTimeOffset.UtcNow;
        var entities = context.ChangeTracker.Entries<IAuditable>().ToList();

        if (entities.Count == 0)
            return;

        var user = httpContextAccessor.HttpContext?.User;
        Guid? userId =
            user?.Identity?.IsAuthenticated == true
            && Guid.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var parsed)
                ? parsed
                : null;

        foreach (EntityEntry<IAuditable> entry in entities)
        {
            if (entry.State == EntityState.Added)
            {
                entry.Property(x => x.CreatedAt).CurrentValue = utcNow;
                entry.Property(x => x.CreatedBy).CurrentValue = userId;
            }

            if (entry.State == EntityState.Modified)
            {
                entry.Property(x => x.UpdatedAt).CurrentValue = utcNow;

                entry.Property(x => x.UpdatedBy).CurrentValue = userId;
            }
        }
    }
}
