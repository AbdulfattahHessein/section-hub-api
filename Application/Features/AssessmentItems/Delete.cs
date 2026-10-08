using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;

namespace Application.Features.AssessmentItems;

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
        ) => AcademicYearResolver.FromAssessmentItemAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var item = await context.AssessmentItems.GetByIdAsync(command.Id, ct);

        // درجات الطلاب المرصودة على هذا البند تحذف معه (Cascade).
        context.AssessmentItems.Remove(item);
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
