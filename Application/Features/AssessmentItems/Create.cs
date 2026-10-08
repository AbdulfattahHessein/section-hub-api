using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Curriculum;
using Domain.Modules.Grading;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.AssessmentItems;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        Guid CourseOfferingId,
        Guid? CurriculumWeekId,
        string Title,
        AssessmentCategory Category,
        decimal MaxScore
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
            RuleFor(x => x.CourseOfferingId).NotEmpty();
            RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
            RuleFor(x => x.Category).IsInEnum();
            RuleFor(x => x.MaxScore).GreaterThan(0);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        if (!await context.CourseOfferings.AnyAsync(x => x.Id == command.CourseOfferingId, ct))
            return CourseOffering.Errors.NotFound(command.CourseOfferingId);

        if (command.CurriculumWeekId.HasValue)
        {
            var week = await context.CurriculumWeeks.SingleOrDefaultAsync(
                x => x.Id == command.CurriculumWeekId.Value,
                ct
            );
            if (week is null)
                return CurriculumWeek.Errors.NotFound(command.CurriculumWeekId.Value);
            if (week.CourseOfferingId != command.CourseOfferingId)
                return AssessmentItem.Errors.WeekMismatch();
        }

        var item = new AssessmentItem
        {
            CourseOfferingId = command.CourseOfferingId,
            CurriculumWeekId = command.CurriculumWeekId,
            Title = command.Title.Trim(),
            Category = command.Category,
            MaxScore = command.MaxScore,
        };

        context.AssessmentItems.Add(item);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(item.Id);
    }
}
