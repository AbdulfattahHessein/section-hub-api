using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.SectionNotices;

public sealed class Create(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(Guid SectionId, Guid CurriculumWeekId, string Content)
        : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SectionId).NotEmpty();
            RuleFor(x => x.CurriculumWeekId).NotEmpty();
            RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var section = await context.Sections.SingleOrDefaultAsync(
            x => x.Id == command.SectionId,
            ct
        );
        if (section is null)
            return Section.Errors.NotFound(command.SectionId);

        var week = await context.CurriculumWeeks.SingleOrDefaultAsync(
            x => x.Id == command.CurriculumWeekId,
            ct
        );
        if (week is null)
            return CurriculumWeek.Errors.NotFound(command.CurriculumWeekId);

        if (week.CourseOfferingId != section.CourseOfferingId)
            return new ValidationError(
                "SectionNotice.WeekMismatch",
                "الأسبوع الأكاديمي لا ينتمي لنفس طرح مقرر السكشن."
            );

        // المعيد ينشر في سكشنه فقط، ويجب أن يكون المعيد الأساسي.
        if (userContext.Roles.Contains(Role.Names.TA))
        {
            var isPrimary = await context.SectionStaff.AnyAsync(
                x => x.SectionId == command.SectionId && x.TA_UserId == userContext.UserId && x.IsPrimary,
                ct
            );
            if (!isPrimary)
                return User.Errors.Forbidden();
        }

        var notice = new SectionNotice
        {
            SectionId = section.Id,
            CurriculumWeekId = week.Id,
            TA_Id = userContext.UserId,
            Content = command.Content.Trim(),
        };

        context.SectionNotices.Add(notice);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(notice.Id);
    }
}
