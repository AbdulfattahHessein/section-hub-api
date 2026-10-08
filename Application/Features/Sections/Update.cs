using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sections;

public sealed class Update(IAppDbContext context)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(Guid Id, string SectionNumber, int MaxCapacity)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromSectionAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.SectionNumber).NotEmpty().MaximumLength(16);
            RuleFor(x => x.MaxCapacity).GreaterThan(0);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var section = await context.Sections.GetByIdAsync(command.Id, ct);

        var number = command.SectionNumber.Trim();
        if (
            number != section.SectionNumber
            && await context.Sections.AnyAsync(
                x => x.CourseOfferingId == section.CourseOfferingId && x.SectionNumber == number,
                ct
            )
        )
            return Section.Errors.DuplicateNumber(number);

        section.SectionNumber = number;
        section.MaxCapacity = command.MaxCapacity;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(section.Id);
    }
}
