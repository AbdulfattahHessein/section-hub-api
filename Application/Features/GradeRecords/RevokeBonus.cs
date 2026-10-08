using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.GradeRecords;

public sealed class RevokeBonus(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<RevokeBonus.Command, BaseResponse>
{
    public sealed record Command(Guid Id)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromBonusRecordAsync(db, Id, ct);
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var bonus = await context.StudentBonusRecords.SingleOrDefaultAsync(
            x => x.Id == command.Id,
            ct
        );
        if (bonus is null)
            return StudentBonusRecord.Errors.NotFound(command.Id);

        // المانح أو الأعلى صلاحية فقط.
        if (bonus.AwardedBy_TA_Id != userContext.UserId)
        {
            var offering = await context.CourseOfferings.SingleAsync(
                x => x.Id == bonus.CourseOfferingId,
                ct
            );
            var canRevoke =
                userContext.IsAdmin
                || offering.LeadInstructorId == userContext.UserId;
            if (!canRevoke)
                return User.Errors.Forbidden();
        }

        context.StudentBonusRecords.Remove(bonus);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(bonus.Id);
    }
}

