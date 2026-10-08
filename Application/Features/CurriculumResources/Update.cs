using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using FluentValidation;

namespace Application.Features.CurriculumResources;

public sealed class Update(IAppDbContext context)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(
        Guid Id,
        string Title,
        Domain.Modules.Curriculum.ResourceType ResourceType,
        string Url,
        Domain.Modules.Curriculum.TargetAudience TargetAudience
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromCurriculumResourceAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
            RuleFor(x => x.ResourceType).IsInEnum();
            RuleFor(x => x.Url).NotEmpty().MaximumLength(2000);
            RuleFor(x => x.TargetAudience).IsInEnum();
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var resource = await context.CurriculumResources.GetByIdAsync(command.Id, ct);

        resource.Title = command.Title.Trim();
        resource.ResourceType = command.ResourceType;
        resource.Url = command.Url.Trim();
        resource.TargetAudience = command.TargetAudience;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(resource.Id);
    }
}
