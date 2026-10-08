using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.SectionNotices;

public sealed class Delete(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromNoticeAsync(db, Id, ct);
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var notice = await context.SectionNotices.SingleOrDefaultAsync(
            x => x.Id == command.Id,
            ct
        );

        if (notice is null)
            return SectionNotice.Errors.NotFound(command.Id);

        if (notice.TA_Id != userContext.UserId && !userContext.IsAdmin)
            return User.Errors.Forbidden();

        context.SectionNotices.Remove(notice);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(notice.Id);
    }
}

