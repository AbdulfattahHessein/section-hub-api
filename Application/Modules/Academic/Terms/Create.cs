using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.Terms;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        Guid AcademicYearId,
        TermType TermType,
        DateTimeOffset StartDate,
        DateTimeOffset EndDate
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromYearAsync(db, AcademicYearId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.AcademicYearId).NotEmpty();
            RuleFor(x => x.TermType).IsInEnum();
            RuleFor(x => x.EndDate)
                .GreaterThan(x => x.StartDate)
                .WithMessage("تاريخ النهاية يجب أن يكون بعد تاريخ البداية.");
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var year = await context.AcademicYears.SingleOrDefaultAsync(
            x => x.Id == command.AcademicYearId,
            ct
        );

        if (year is null)
            return AcademicYear.Errors.NotFound(command.AcademicYearId);

        if (
            await context.Terms.AnyAsync(
                x => x.AcademicYearId == command.AcademicYearId && x.TermType == command.TermType,
                ct
            )
        )
            return Term.Errors.DuplicateType(command.AcademicYearId, command.TermType);

        var term = new Term
        {
            AcademicYearId = year.Id,
            TermType = command.TermType,
            StartDate = command.StartDate,
            EndDate = command.EndDate,
        };

        context.Terms.Add(term);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(term.Id);
    }
}
