using Application.Authentication;
using Application.Common.Authorization;
using Application.Common.CQRS;
using Application.Database;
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
    ) : IResultRequest<BaseResponse>;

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
            var session = await SectionAccess.GetAccessibleSessionAsync(
                context,
                userContext,
                command.SessionId.Value,
                ct
            );
            if (session is null)
                return User.Errors.Forbidden();
            sessionId = session.Id;
        }
        else if (!SectionAccess.IsAdmin(userContext))
        {
            var offeringSections = await context
                .Sections.Where(x => x.CourseOfferingId == command.CourseOfferingId)
                .Select(x => x.Id)
                .ToListAsync(ct);

            var isLead = await context.CourseOfferings.AnyAsync(
                x => x.Id == command.CourseOfferingId && x.LeadInstructorId == userContext.UserId,
                ct
            );
            var isStaff = await context.SectionStaff.AnyAsync(
                x => offeringSections.Contains(x.SectionId) && x.TA_UserId == userContext.UserId,
                ct
            );
            if (!isLead && !isStaff)
                return User.Errors.Forbidden();
        }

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
