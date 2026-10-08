using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;

namespace Application.Features.ScheduleSlots;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromScheduleSlotAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var slot = await context.SectionScheduleSlots.GetByIdAsync(command.Id, ct);

        context.SectionScheduleSlots.Remove(slot);
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
