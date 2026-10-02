using Domain.Common;
using Domain.Common.Exceptions;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Database.Extensions;

public static class QueryableExtensions
{
    public static async Task<TEntity> GetByIdAsync<TEntity, TKey>(
        this IQueryable<TEntity> queryable,
        TKey id,
        CancellationToken ct = default
    )
        where TEntity : IBaseEntity<TKey>
        where TKey : struct, IEquatable<TKey>
    {
        var entity = await queryable.FirstOrDefaultAsync(e => e.Id.Equals(id), ct);

        return entity
            ?? throw new DbEntityRecordNotFoundException(
                $"Entity of type {typeof(TEntity).Name} with id {id} not found."
            );
    }

    public static async Task<TResult> GetByIdAsync<TEntity, TKey, TResult>(
        this IQueryable<TEntity> queryable,
        TKey id,
        Expression<Func<TEntity, TResult>> selector,
        CancellationToken ct = default
    )
        where TEntity : IBaseEntity<TKey>
        where TKey : struct, IEquatable<TKey>
    {
        var result = await queryable
            .Where(e => e.Id.Equals(id))
            .Select(selector)
            .FirstOrDefaultAsync(ct);

        return result
            ?? throw new DbEntityRecordNotFoundException(
                $"Entity of type {typeof(TEntity).Name} with id {id} not found."
            );
    }
}
