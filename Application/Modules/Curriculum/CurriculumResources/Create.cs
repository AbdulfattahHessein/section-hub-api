using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumResources;

public sealed class Create(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        Guid CurriculumWeekId,
        string Title,
        ResourceType ResourceType,
        string Url,
        bool IsPublic
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromCurriculumWeekAsync(db, CurriculumWeekId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.CurriculumWeekId).NotEmpty();
            RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
            RuleFor(x => x.ResourceType).IsInEnum();
            RuleFor(x => x.Url).NotEmpty().MaximumLength(2000);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var offeringId = await context
            .CurriculumWeeks.Where(x => x.Id == command.CurriculumWeekId)
            .Select(x => (Guid?)x.CourseOfferingId)
            .SingleOrDefaultAsync(ct);

        if (offeringId is null)
            return CurriculumWeek.Errors.NotFound(command.CurriculumWeekId);

        if (!await context.Sections.CanAccessOfferingAsync(context, userContext, offeringId.Value, ct))
            return User.Errors.Forbidden();

        var url = command.Url.Trim();
        var title = command.Title.Trim();

        // A duplicate row in the same week is a data error, not a second material: the weekly
        // page would show the same link twice. Checked here and enforced by a unique index.
        var duplicateUrl = await context.CurriculumResources.AnyAsync(
            x => x.CurriculumWeekId == command.CurriculumWeekId && x.Url == url,
            ct
        );
        if (duplicateUrl)
            return CurriculumResource.Errors.DuplicateUrl(url);

        var duplicateTitle = await context.CurriculumResources.AnyAsync(
            x => x.CurriculumWeekId == command.CurriculumWeekId && x.Title == title,
            ct
        );
        if (duplicateTitle)
            return CurriculumResource.Errors.DuplicateTitle(title);

        var resource = new CurriculumResource
        {
            CurriculumWeekId = command.CurriculumWeekId,
            Title = title,
            ResourceType = command.ResourceType,
            Url = url,
            IsPublic = command.IsPublic,
        };

        context.CurriculumResources.Add(resource);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(resource.Id);
    }
}
