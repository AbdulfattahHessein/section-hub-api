using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sections;

public sealed class Update(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Update.Command>
{
    public sealed record Command(Guid Id, string SectionNumber, int MaxCapacity)
        : IResultRequest,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSectionAsync(db, Id, ct);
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

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var section = await context.Sections.GetByIdAsync(command.Id, ct);

        if (!await context.Sections.CanTeachSectionAsync(context, userContext, section.Id, ct))
            return User.Errors.Forbidden();

        var number = command.SectionNumber.Trim();
        if (
            number != section.SectionNumber
            && await context.Sections.AnyAsync(
                x => x.CourseOfferingId == section.CourseOfferingId && x.SectionNumber == number,
                ct
            )
        )
            return Section.Errors.DuplicateNumber(number);

        // Shrinking below the roster would leave the section over capacity with no way
        // back in: every later enrolment is refused, and nothing points at why.
        var enrolled = await context.SectionEnrollments.CountAsync(
            x => x.SectionId == section.Id,
            ct
        );
        if (command.MaxCapacity < enrolled)
            return Section.Errors.CapacityBelowEnrolled(enrolled, command.MaxCapacity);

        section.SectionNumber = number;
        section.MaxCapacity = command.MaxCapacity;

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
