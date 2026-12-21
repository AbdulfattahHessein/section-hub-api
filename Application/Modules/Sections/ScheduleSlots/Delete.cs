using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;

namespace Application.Modules.Sections.ScheduleSlots;

public sealed class Delete(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Delete.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromScheduleSlotAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var slot = await context.SectionScheduleSlots.GetByIdAsync(command.Id, ct);

        if (!await context.Sections.CanTeachSectionAsync(context, userContext, slot.SectionId, ct))
            return User.Errors.Forbidden();

        context.SectionScheduleSlots.Remove(slot);
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
