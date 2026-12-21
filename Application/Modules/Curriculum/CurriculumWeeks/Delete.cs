using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumWeeks;

public sealed class Delete(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Delete.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromCurriculumWeekAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var week = await context.CurriculumWeeks.SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (week is null)
            return CurriculumWeek.Errors.NotFound(command.Id);

        if (!await context.Sections.CanAccessOfferingAsync(context, userContext, week.CourseOfferingId, ct))
            return User.Errors.Forbidden();

        // Related resources and notices cascade-delete automatically.
        context.CurriculumWeeks.Remove(week);
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
