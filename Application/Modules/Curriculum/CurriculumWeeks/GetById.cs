using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumWeeks;

public sealed class GetById(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Result<GetAll.Response>> Handle(Query query, CancellationToken ct = default)
    {
        var canViewPrivate = await context.HasPermissionAsync(
            userContext,
            Permissions.CurriculumResources.ViewPrivate,
            ct
        );

        var weeks = context.CurriculumWeeks.Where(x => x.Id == query.Id);

        // Same row scope as the list: knowing an id is not knowing the week.
        var scope = context.RelatedOfferingIds(userContext);
        if (scope is not null)
            weeks = weeks.Where(x => scope.Contains(x.CourseOfferingId));

        // ...and the same publication rule: a draft week is not a student's to read, even by id.
        var teaching = context.TeachingOfferingIds(userContext);
        if (teaching is not null)
            weeks = weeks.Where(x => x.IsPublished || teaching.Contains(x.CourseOfferingId));

        var week = await weeks.Select(GetAll.SelectorFor(canViewPrivate)).SingleOrDefaultAsync(ct);

        if (week is not null)
            return week;

        var exists = await context.CurriculumWeeks.AnyAsync(x => x.Id == query.Id, ct);

        return exists ? User.Errors.Forbidden() : CurriculumWeek.Errors.NotFound(query.Id);
    }
    }
