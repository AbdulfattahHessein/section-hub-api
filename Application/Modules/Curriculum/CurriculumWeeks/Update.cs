using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumWeeks;

public sealed class Update(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Update.Command>
{
    public sealed record Command(Guid Id, int WeekNumber, string Title, string? Objectives)
        : IResultRequest,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromCurriculumWeekAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.WeekNumber).GreaterThan(0);
            RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
            RuleFor(x => x.Objectives).MaximumLength(2000);
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var week = await context.CurriculumWeeks.GetByIdAsync(command.Id, ct);

        if (!await context.Sections.CanAccessOfferingAsync(context, userContext, week.CourseOfferingId, ct))
            return User.Errors.Forbidden();

        if (
            command.WeekNumber != week.WeekNumber
            && await context.CurriculumWeeks.AnyAsync(
                x =>
                    x.CourseOfferingId == week.CourseOfferingId
                    && x.WeekNumber == command.WeekNumber,
                ct
            )
        )
            return CurriculumWeek.Errors.DuplicateWeekNumber(command.WeekNumber);

        week.WeekNumber = command.WeekNumber;
        week.Title = command.Title.Trim();
        week.Objectives = command.Objectives?.Trim();

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
