using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumResources;

public sealed class Update(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Update.Command>
{
    public sealed record Command(
        Guid Id,
        string Title,
        Domain.Modules.Curriculum.ResourceType ResourceType,
        string Url,
        bool IsPublic
    ) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromCurriculumResourceAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
            RuleFor(x => x.ResourceType).IsInEnum();
            RuleFor(x => x.Url).NotEmpty().MaximumLength(2000);
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var resource = await context.CurriculumResources.GetByIdAsync(command.Id, ct);

        var offeringId = await context
            .CurriculumWeeks.Where(x => x.Id == resource.CurriculumWeekId)
            .Select(x => x.CourseOfferingId)
            .SingleAsync(ct);

        if (!await context.Sections.CanAccessOfferingAsync(context, userContext, offeringId, ct))
            return User.Errors.Forbidden();

        resource.Title = command.Title.Trim();
        resource.ResourceType = command.ResourceType;
        resource.Url = command.Url.Trim();
        resource.IsPublic = command.IsPublic;

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
