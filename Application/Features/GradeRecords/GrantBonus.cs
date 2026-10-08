using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.GradeRecords;

public sealed class GrantBonus(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GrantBonus.Command, BaseResponse>
{
    public sealed record Command(
        Guid StudentId,
        Guid CourseOfferingId,
        Guid? SessionId,
        decimal Points,
        string Reason
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromOfferingAsync(db, CourseOfferingId, ct);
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
        await context.SaveChangesAsync(ct);

        return new BaseResponse(bonus.Id);
    }
}
