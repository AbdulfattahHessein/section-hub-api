using System.Reflection;
using Application.Common.Academic;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Common.CQRS.Behaviors;

/// <summary>
/// Blocks any <see cref="IGuardArchivedYear"/> command whose academic year is archived,
/// before the handler runs. Returns the same AlreadyArchived error the handlers use,
/// so the API response shape does not change.
/// </summary>
public sealed class ArchivedYearGuardBehavior<TRequest, TResponse>(IAppDbContext db)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        if (request is not IGuardArchivedYear guard)
            return await next(cancellationToken);

        // Only Result / Result<T> responses can carry a domain error.
        if (!typeof(Result).IsAssignableFrom(typeof(TResponse)))
            return await next(cancellationToken);

        var yearId = await guard.ResolveAcademicYearIdAsync(db, cancellationToken);

        // Entity missing -> let the handler return its own NotFound.
        if (yearId is null)
            return await next(cancellationToken);

        var isArchived = await db
            .AcademicYears.Where(y => y.Id == yearId.Value)
            .Select(y => y.IsArchived)
            .SingleOrDefaultAsync(cancellationToken);

        if (!isArchived)
            return await next(cancellationToken);

        return FromError<TResponse>(AcademicYear.Errors.AlreadyArchived());
    }

    private static TOut FromError<TOut>(Error error)
    {
        // Non-generic Result: implicit operator Result(Error) is directly applicable.
        if (typeof(TOut) == typeof(Result))
            return (TOut)(object)Result.Failure(error);

        // Generic Result<T>: invoke its public implicit operator from Error.
        var op = typeof(TOut).GetMethod(
            "op_Implicit",
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types: [typeof(Error)],
            modifiers: null
        );

        if (op is not null)
            return (TOut)op.Invoke(null, [error])!;

        throw new InvalidOperationException(
            $"ArchivedYearGuardBehavior cannot build {typeof(TOut).Name} from an Error."
        );
    }
}
