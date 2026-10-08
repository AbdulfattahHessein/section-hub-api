using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Offerings;

public sealed class Update(IAppDbContext context)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(Guid Id, Guid LeadInstructorId, decimal YearWorkMaxScore)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromOfferingAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.LeadInstructorId).NotEmpty();
            RuleFor(x => x.YearWorkMaxScore).GreaterThan(0);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var offering = await context.CourseOfferings.GetByIdAsync(command.Id, ct);

        var instructor = await context
            .Users.Include(x => x.UserRoles)
                .ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == command.LeadInstructorId, ct);

        if (instructor is null || !instructor.IsActive || instructor.UserType != UserType.Professor)
            return CourseOffering.Errors.InvalidLeadInstructor();

        offering.LeadInstructorId = instructor.Id;
        offering.YearWorkMaxScore = command.YearWorkMaxScore;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(offering.Id);
    }
}
