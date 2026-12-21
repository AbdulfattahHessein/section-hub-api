using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;

namespace Application.Modules.Curriculum.CurriculumWeeks;

public sealed class Unpublish(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Unpublish.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromCurriculumWeekAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var week = await context.CurriculumWeeks.GetByIdAsync(command.Id, ct);

        if (!await context.Sections.CanAccessOfferingAsync(context, userContext, week.CourseOfferingId, ct))
            return User.Errors.Forbidden();

        week.IsPublished = false;
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
