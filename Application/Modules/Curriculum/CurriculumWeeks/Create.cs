using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumWeeks;

public sealed class Create(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        Guid CourseOfferingId,
        int WeekNumber,
        string Title,
        string? Objectives
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromOfferingAsync(db, CourseOfferingId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.CourseOfferingId).NotEmpty();
            RuleFor(x => x.WeekNumber).GreaterThan(0);
            RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
            RuleFor(x => x.Objectives).MaximumLength(2000);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        if (!await context.CourseOfferings.AnyAsync(x => x.Id == command.CourseOfferingId, ct))
            return CourseOffering.Errors.NotFound(command.CourseOfferingId);

        if (
            !await context.Sections.CanAccessOfferingAsync(
                context,
                userContext,
                command.CourseOfferingId,
                ct
            )
        )
            return User.Errors.Forbidden();

        if (
            await context.CurriculumWeeks.AnyAsync(
                x =>
                    x.CourseOfferingId == command.CourseOfferingId
                    && x.WeekNumber == command.WeekNumber,
                ct
            )
        )
            return CurriculumWeek.Errors.DuplicateWeekNumber(command.WeekNumber);

        var week = new CurriculumWeek
        {
            CourseOfferingId = command.CourseOfferingId,
            WeekNumber = command.WeekNumber,
            Title = command.Title.Trim(),
            Objectives = command.Objectives?.Trim(),
        };

        context.CurriculumWeeks.Add(week);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(week.Id);
    }
}
