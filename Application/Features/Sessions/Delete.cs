using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sessions;

public sealed class Delete(IAppDbContext context) : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromSessionAsync(db, Id, ct);
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var session = await context.ActualSectionSessions.GetByIdAsync(command.Id, ct);

        // Sessions carrying evidence (attendance/grades/bonus) are history:
        // cancel them instead of deleting.
        if (
            await context.AttendanceRecords.AnyAsync(
                x => x.ActualSectionSessionId == session.Id,
                ct
            )
            || await context.StudentGradeRecords.AnyAsync(
                x => x.ActualSectionSessionId == session.Id,
                ct
            )
            || await context.StudentBonusRecords.AnyAsync(
                x => x.ActualSectionSessionId == session.Id,
                ct
            )
        )
            return new ValidationError(
                "Session.HasRecords",
                "لا يمكن حذف جلسة عليها حضور أو درجات مسجلة — قم بإلغائها بدلاً من ذلك."
            );

        context.ActualSectionSessions.Remove(session);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
