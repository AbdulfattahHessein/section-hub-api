using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;

namespace Application.Features.CurriculumResources;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command>
{
    public sealed record Command(Guid Id)
        : IResultRequest,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromCurriculumResourceAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var resource = await context.CurriculumResources.GetByIdAsync(command.Id, ct);

        context.CurriculumResources.Remove(resource);
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
