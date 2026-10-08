using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sections;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(Guid CourseOfferingId, string SectionNumber, int MaxCapacity)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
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
            RuleFor(x => x.SectionNumber).NotEmpty().MaximumLength(16);
            RuleFor(x => x.MaxCapacity).GreaterThan(0);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        if (!await context.CourseOfferings.AnyAsync(x => x.Id == command.CourseOfferingId, ct))
            return CourseOffering.Errors.NotFound(command.CourseOfferingId);

        var number = command.SectionNumber.Trim();

        if (
            await context.Sections.AnyAsync(
                x => x.CourseOfferingId == command.CourseOfferingId && x.SectionNumber == number,
                ct
            )
        )
            return Section.Errors.DuplicateNumber(number);

        var section = new Section
        {
            CourseOfferingId = command.CourseOfferingId,
            SectionNumber = number,
            MaxCapacity = command.MaxCapacity,
        };

        context.Sections.Add(section);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(section.Id);
    }
}
