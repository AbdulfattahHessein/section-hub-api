using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;

namespace Application.Modules.Curriculum.CurriculumWeeks;

public sealed class GetById(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Result<GetAll.Response>> Handle(Query query, CancellationToken ct = default)
    {
        var canViewPrivate = await context.HasPermissionAsync(
            userContext,
            Permission.Permissions.CurriculumResources.ViewPrivate,
            ct
        );

        return await context.CurriculumWeeks.GetByIdAsync(
            query.Id,
            GetAll.SelectorFor(canViewPrivate),
            ct
        );
    }
}
