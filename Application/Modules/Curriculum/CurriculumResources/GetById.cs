using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;

namespace Application.Modules.Curriculum.CurriculumResources;

public sealed class GetById(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Result<GetAll.Response>> Handle(Query query, CancellationToken ct = default)
    {
        var response = await context.CurriculumResources.GetByIdAsync(
            query.Id,
            GetAll.Selector,
            ct
        );

        if (
            !response.IsPublic
            && !await context.HasPermissionAsync(
                userContext,
                Permission.Permissions.CurriculumResources.ViewPrivate,
                ct
            )
        )
            return User.Errors.Forbidden();

        return response;
    }
}
