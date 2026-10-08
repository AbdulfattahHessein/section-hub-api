using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.CurriculumWeeks;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromCurriculumWeekAsync(db, Id, ct);
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var week = await context.CurriculumWeeks.SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (week is null)
            return CurriculumWeek.Errors.NotFound(command.Id);

        // الموارد والإعلانات المرتبطة تحذف تلقائيا (Cascade).
        context.CurriculumWeeks.Remove(week);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(week.Id);
    }
}
