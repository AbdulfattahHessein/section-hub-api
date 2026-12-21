using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumResources;

public sealed class Delete(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Delete.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromCurriculumResourceAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var resource = await context.CurriculumResources.GetByIdAsync(command.Id, ct);

        var offeringId = await context
            .CurriculumWeeks.Where(x => x.Id == resource.CurriculumWeekId)
            .Select(x => x.CourseOfferingId)
            .SingleAsync(ct);

        if (!await context.Sections.CanAccessOfferingAsync(context, userContext, offeringId, ct))
            return User.Errors.Forbidden();

        context.CurriculumResources.Remove(resource);
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
