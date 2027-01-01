using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumResources;

public sealed class GetById(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Result<GetAll.Response>> Handle(Query query, CancellationToken ct = default)
    {
        if (!await context.CurriculumResources.AnyAsync(x => x.Id == query.Id, ct))
            return CurriculumResource.Errors.NotFound(query.Id);

        // The list's relation and publication rules, applied to a single row as well: a week id
        // is not permission to read another course's material, and a draft week's file is staff
        // material even when the resource itself is marked public.
        var row = context.CurriculumResources.Where(x => x.Id == query.Id);

        var scope = context.RelatedOfferingIds(userContext);
        if (
            scope is not null
            && !await row.AnyAsync(x => scope.Contains(x.CurriculumWeek.CourseOfferingId), ct)
        )
            return User.Errors.Forbidden();

        var teaching = context.TeachingOfferingIds(userContext);
        if (
            teaching is not null
            && !await row.AnyAsync(
                x =>
                    x.CurriculumWeek.IsPublished
                    || teaching.Contains(x.CurriculumWeek.CourseOfferingId),
                ct
            )
        )
            return User.Errors.Forbidden();

        var response = await context.CurriculumResources.GetByIdAsync(
            query.Id,
            GetAll.Selector,
            ct
        );

        if (
            !response.IsPublic
            && !await context.HasPermissionAsync(
                userContext,
                Permissions.CurriculumResources.ViewPrivate,
                ct
            )
        )
            return User.Errors.Forbidden();

        return response;
    }
}
