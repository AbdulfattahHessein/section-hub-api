using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.Terms;

public sealed class SetCurrent(IAppDbContext context) : IResultRequestHandler<SetCurrent.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromTermAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var term = await context.Terms.GetByIdAsync(command.Id, ct);

        // "Current" is a per-year marker: each academic year keeps its own, so
        // switching to an older year does not steal the marker from the active one.
        await context
            .Terms.Where(x =>
                x.IsCurrent && x.Id != term.Id && x.AcademicYearId == term.AcademicYearId
            )
            .ExecuteUpdateAsync(x => x.SetProperty(t => t.IsCurrent, false), ct);

        term.IsCurrent = true;
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
