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
        : IResultRequest<BaseResponse>;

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

        if (
            instructor is null
            || !instructor.IsActive
            || !instructor.UserRoles.Any(x => x.Role.Name == Role.Names.LeadInstructor)
        )
            return CourseOffering.Errors.InvalidLeadInstructor();

        offering.LeadInstructorId = instructor.Id;
        offering.YearWorkMaxScore = command.YearWorkMaxScore;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(offering.Id);
    }
}
