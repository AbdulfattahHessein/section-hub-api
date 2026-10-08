using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sections;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromSectionAsync(db, Id, ct);
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var section = await context.Sections.SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (section is null)
            return Section.Errors.NotFound(command.Id);

        if (await context.ActualSectionSessions.AnyAsync(x => x.SectionId == command.Id, ct))
            return new ValidationError(
                "Section.HasSessions",
                "لا يمكن حذف السكشن لأنه يحتوي على جلسات منفذة."
            );

        context.Sections.Remove(section);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(section.Id);
    }
}
