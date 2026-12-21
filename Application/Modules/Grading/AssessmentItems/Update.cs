using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;

namespace Application.Modules.Grading.AssessmentItems;

public sealed class Update(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Update.Command>
{
    public sealed record Command(Guid Id, string Title, Guid? CurriculumWeekId, decimal MaxScore)
        : IResultRequest,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromAssessmentItemAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
            RuleFor(x => x.MaxScore).GreaterThan(0);
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var item = await context.AssessmentItems.GetByIdAsync(command.Id, ct);

        if (!await context.Sections.CanAccessOfferingAsync(context, userContext, item.CourseOfferingId, ct))
            return User.Errors.Forbidden();

        item.Title = command.Title.Trim();
        item.MaxScore = command.MaxScore;
        item.CurriculumWeekId = command.CurriculumWeekId;

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
