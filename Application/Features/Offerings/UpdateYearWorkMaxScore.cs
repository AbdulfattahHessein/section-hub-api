using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;

namespace Application.Features.Offerings;

/// <summary>
/// Lead-scoped score edit: the offering lead may change only the year-work
/// max score of their own offering (never the instructor). Admins unrestricted.
/// </summary>
public sealed class UpdateYearWorkMaxScore(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<UpdateYearWorkMaxScore.Command, BaseResponse>
{
    public sealed record Command(Guid Id, decimal YearWorkMaxScore)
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
            RuleFor(x => x.YearWorkMaxScore).GreaterThan(0);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var offering = await context.CourseOfferings.GetByIdAsync(command.Id, ct);

        if (!userContext.IsAdmin && offering.LeadInstructorId != userContext.UserId)
            return User.Errors.Forbidden();

        offering.YearWorkMaxScore = command.YearWorkMaxScore;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(offering.Id);
    }
}
