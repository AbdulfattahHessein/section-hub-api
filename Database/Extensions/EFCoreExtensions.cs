using Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Linq.Expressions;

namespace Database.Extensions;

internal static class EFCoreExtensions
{
    public static IndexBuilder HasSoftDeleteFilter(this IndexBuilder indexBuilder)
    {
        return indexBuilder.HasFilter($"{nameof(ISoftDeletable.IsDeleted)} = 0");
    }

    public static void ApplySoftDeleteConfiguration(this ModelBuilder modelBuilder)
    {
        #region Soft Delete Notes

        //Owned Entities:
        // Stored in the same table as their owner
        // Don't need their own soft delete logic

        //Base Type Check:
        // Prevents duplicate configuration on derived entities
        // Useful when you have Table - Per - Hierarchy(TPH) or Table-Per - Type(TPT) inheritance
        // The base class configuration automatically applies to derived classes

        #endregion Soft Delete Notes

        // Apply configuration to all entities that implement ISoftDelete
        // This is the most robust approach using reflection and proper type checking
        var deletedAtPropName = nameof(ISoftDeletable.DeletedAtUtc);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Skip owned entities and derived types (only configure root entities)
            if (entityType.IsOwned() || entityType.BaseType != null)
                continue;

            // Check if entity implements ISoftDeletable
            if (!typeof(ISoftDeletable).IsAssignableFrom(entityType.ClrType))
                continue;

            var entity = modelBuilder.Entity(entityType.ClrType);

            var entityName = entityType.ClrType.Name;

            // 1. Apply Global Query Filter: e => e.DeletedAtUtc == null
            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var propertyAccess = Expression.PropertyOrField(parameter, deletedAtPropName);
            var isNull = Expression.Equal(
                propertyAccess,
                Expression.Constant(null, typeof(DateTimeOffset?))
            );
            var lambda = Expression.Lambda(isNull, parameter);

            entity.HasQueryFilter(lambda);

            // 2. Configure DeletedAt Property
            entity.Property(deletedAtPropName).IsRequired(false);

            // 3. Filtered Index for Deleted Records (Audit / History / Cleanup jobs)
            // مفيد جداً للـ Background Jobs التي تحذف السجلات بعد 30 يوماً أو تسترجع المحذوفات مؤخراً
            entity
                .HasIndex(deletedAtPropName)
                .HasDatabaseName($"IX_{entityName}_{deletedAtPropName}")
                .HasFilter($"[{deletedAtPropName}] IS NOT NULL");
        }
    }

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
