using System.Globalization;
using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using Domain.Modules.Notifications;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Grading.GradeRecords;

public sealed class GrantBonus(
    IAppDbContext context,
    IUserContext userContext,
    INotificationDispatcher notifications
) : IResultRequestHandler<GrantBonus.Command, BaseResponse>
{
    public sealed record Command(
        Guid StudentId,
        Guid CourseOfferingId,
        Guid? SessionId,
        decimal Points,
        string Reason
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromOfferingAsync(db, CourseOfferingId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.StudentId).NotEmpty();
            RuleFor(x => x.CourseOfferingId).NotEmpty();
            RuleFor(x => x.Points).GreaterThan(0);
            RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        if (!await context.CourseOfferings.AnyAsync(x => x.Id == command.CourseOfferingId, ct))
            return Domain.Modules.Academic.CourseOffering.Errors.NotFound(command.CourseOfferingId);

        if (!await context.Users.AnyAsync(x => x.Id == command.StudentId, ct))
            return User.Errors.NotFound(command.StudentId);

        // Same rule as the grade sheet: bonus is part of a student's year-work for the
        // offering, so someone who is not enrolled there has no total to add it to.
        if (
            !await context.SectionEnrollments.AnyAsync(
                x =>
                    x.StudentId == command.StudentId
                    && x.Section.CourseOfferingId == command.CourseOfferingId,
                ct
            )
        )
            return StudentBonusRecord.Errors.StudentNotEnrolled();

        Guid? sessionId = null;
        if (command.SessionId.HasValue)
        {
            var session = await context.ActualSectionSessions.AccessibleSessionAsync(
                userContext,
                command.SessionId.Value,
                ct
            );
            if (session is null)
                return User.Errors.Forbidden();
            sessionId = session.Id;
        }
        else if (
            !await context.Sections.CanAccessOfferingAsync(
                context,
                userContext,
                command.CourseOfferingId,
                ct
            )
        )
            return User.Errors.Forbidden();

        var bonus = new StudentBonusRecord
        {
            StudentId = command.StudentId,
            CourseOfferingId = command.CourseOfferingId,
            ActualSectionSessionId = sessionId,
            Points = command.Points,
            Reason = command.Reason.Trim(),
            AwardedBy_TA_Id = userContext.UserId,
        };

        context.StudentBonusRecords.Add(bonus);

        await notifications.NotifyAsync(
            bonus.StudentId,
            NotificationType.Grades,
            "درجات بونص",
            $"أُضيفت إليك {bonus.Points.ToString(CultureInfo.InvariantCulture)} درجة بونص."
                + $" السبب: {bonus.Reason}",
            bonus.Id,
            nameof(StudentBonusRecord),
            ct
        );

        await context.SaveChangesAsync(ct);

        return new BaseResponse(bonus.Id);
    }
}
