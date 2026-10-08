using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using FluentValidation;

namespace Application.Features.CurriculumWeeks;

public sealed class Publish(IAppDbContext context)
    : IResultRequestHandler<Publish.Command, BaseResponse>
{
    public sealed record Command(Guid Id)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromCurriculumWeekAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var week = await context.CurriculumWeeks.GetByIdAsync(command.Id, ct);

        week.IsPublished = true;
        await context.SaveChangesAsync(ct);

        return new BaseResponse(week.Id);
    }
}
