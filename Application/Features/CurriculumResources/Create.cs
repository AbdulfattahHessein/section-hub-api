using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Curriculum;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.CurriculumResources;

public sealed class Create(IAppDbContext context)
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
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromCurriculumWeekAsync(db, CurriculumWeekId, ct);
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
        if (!await context.CurriculumWeeks.AnyAsync(x => x.Id == command.CurriculumWeekId, ct))
            return CurriculumWeek.Errors.NotFound(command.CurriculumWeekId);

        var resource = new CurriculumResource
        {
            CurriculumWeekId = command.CurriculumWeekId,
            Title = command.Title.Trim(),
            ResourceType = command.ResourceType,
            Url = command.Url.Trim(),
            IsPublic = command.IsPublic,
        };

        context.CurriculumResources.Add(resource);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(resource.Id);
    }
}
