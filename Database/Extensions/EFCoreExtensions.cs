using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Database.Extensions;

internal static class EFCoreExtensions
{
    public static void ApplyNewSequentialIdConfiguration(this ModelBuilder modelBuilder)
    {
        var entityTypes = modelBuilder
            .Model.GetEntityTypes()
            .Where(e => typeof(IBaseEntity<Guid>).IsAssignableFrom(e.ClrType));

        foreach (var entity in entityTypes)
        {
            modelBuilder
                .Entity(entity.ClrType)
                .Property(nameof(IBaseEntity<>.Id))
                .HasDefaultValueSql("NEWSEQUENTIALID()");
        }
    }
}
