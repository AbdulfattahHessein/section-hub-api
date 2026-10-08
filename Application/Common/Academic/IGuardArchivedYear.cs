using Application.Database;

namespace Application.Common.Academic;

/// <summary>
/// Marker for write commands that must be blocked when their academic year is archived.
/// The command itself knows how to resolve its year; the guard behavior enforces it.
/// Return null when the target entity does not exist — the handler will return NotFound.
/// </summary>
public interface IGuardArchivedYear
{
    Task<Guid?> ResolveAcademicYearIdAsync(
        IAppDbContext db,
        CancellationToken cancellationToken
    );
}
