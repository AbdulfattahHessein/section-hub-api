using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Offerings;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        Guid CourseId,
        Guid TermId,
        Guid LeadInstructorId,
        decimal YearWorkMaxScore
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromTermAsync(db, TermId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.CourseId).NotEmpty();
            RuleFor(x => x.TermId).NotEmpty();
            RuleFor(x => x.LeadInstructorId).NotEmpty();
            RuleFor(x => x.YearWorkMaxScore).GreaterThan(0);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        if (!await context.Courses.AnyAsync(x => x.Id == command.CourseId, ct))
            return Course.Errors.NotFound(command.CourseId);

        var term = await context
            .Terms.Include(x => x.AcademicYear)
            .SingleOrDefaultAsync(x => x.Id == command.TermId, ct);

        if (term is null)
            return Term.Errors.NotFound(command.TermId);

        var instructor = await context
            .Users.Include(x => x.UserRoles)
                .ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == command.LeadInstructorId, ct);

        if (instructor is null || !instructor.IsActive || instructor.UserType != UserType.Professor)
            return CourseOffering.Errors.InvalidLeadInstructor();

        if (
            await context.CourseOfferings.AnyAsync(
                x => x.CourseId == command.CourseId && x.TermId == command.TermId,
                ct
            )
        )
            return CourseOffering.Errors.DuplicateOffering();

        var offering = new CourseOffering
        {
            CourseId = command.CourseId,
            TermId = command.TermId,
            LeadInstructorId = instructor.Id,
            YearWorkMaxScore = command.YearWorkMaxScore,
        };

        context.CourseOfferings.Add(offering);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(offering.Id);
    }
}
