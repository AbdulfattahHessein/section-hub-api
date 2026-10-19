using System.Globalization;
using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using Domain.Modules.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Grading.GradeRecords;

public sealed class RevokeBonus(
    IAppDbContext context,
    IUserContext userContext,
    INotificationDispatcher notifications
) : IResultRequestHandler<RevokeBonus.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromBonusRecordAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var bonus = await context.StudentBonusRecords.SingleOrDefaultAsync(
            x => x.Id == command.Id,
            ct
        );
        if (bonus is null)
            return StudentBonusRecord.Errors.NotFound(command.Id);

        // Only the granter or a higher privilege may revoke.
        if (bonus.AwardedBy_TA_Id != userContext.UserId)
        {
            var offering = await context.CourseOfferings.SingleAsync(
                x => x.Id == bonus.CourseOfferingId,
                ct
            );
            var canRevoke = userContext.IsAdmin || offering.LeadInstructorId == userContext.UserId;
            if (!canRevoke)
                return User.Errors.Forbidden();
        }

        context.StudentBonusRecords.Remove(bonus);

        await notifications.NotifyAsync(
            bonus.StudentId,
            NotificationType.Grades,
            "سحب درجات بونص",
            $"سُحبت منك {bonus.Points.ToString(CultureInfo.InvariantCulture)} درجة بونص."
                + $" السبب: {bonus.Reason}",
            bonus.Id,
            nameof(StudentBonusRecord),
            ct
        );

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
