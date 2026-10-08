using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Terms;

public sealed class Update(IAppDbContext context)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(
        Guid Id,
        TermType TermType,
        DateTimeOffset StartDate,
        DateTimeOffset EndDate
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromTermAsync(db, Id, ct);
    };

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.TermType).IsInEnum();
            RuleFor(x => x.EndDate)
                .GreaterThan(x => x.StartDate)
                .WithMessage("تاريخ النهاية يجب أن يكون بعد تاريخ البداية.");
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var term = await context
            .Terms.Include(x => x.AcademicYear)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (term is null)
            return Term.Errors.NotFound(command.Id);

        if (
            command.TermType != term.TermType
            && await context.Terms.AnyAsync(
                x => x.AcademicYearId == term.AcademicYearId && x.TermType == command.TermType,
                ct
            )
        )
            return Term.Errors.DuplicateType(term.AcademicYearId, command.TermType);

        term.TermType = command.TermType;
        term.StartDate = command.StartDate;
        term.EndDate = command.EndDate;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(term.Id);
    }
}
