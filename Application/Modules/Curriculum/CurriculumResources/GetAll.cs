using System.Linq.Expressions;
using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumResources;

public sealed class GetAll(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? CurriculumWeekId, bool? IsPublic)
        : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid CurriculumWeekId { get; init; }
        public required string Title { get; init; }
        public required ResourceType ResourceType { get; init; }
        public required string Url { get; init; }
        public required bool IsPublic { get; init; }
    };

    public static Expression<Func<CurriculumResource, Response>> Selector =>
        r => new Response
        {
            Id = r.Id,
            CurriculumWeekId = r.CurriculumWeekId,
            Title = r.Title,
            ResourceType = r.ResourceType,
            Url = r.Url,
            IsPublic = r.IsPublic,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var canViewPrivate = await context.HasPermissionAsync(
            userContext,
            Permissions.CurriculumResources.ViewPrivate,
            ct
        );

        return await context
            .CurriculumResources.ApplyFilters(query, canViewPrivate, context, userContext)
            .OrderBy(x => x.Title)
            .Select(Selector)
            .ToListAsync(ct);
    }
}

file static class Filter
{
    public static IQueryable<CurriculumResource> ApplyFilters(
        this IQueryable<CurriculumResource> resources,
        GetAll.Query q,
        bool canViewPrivate,
        IAppDbContext context,
        IUserContext userContext
    )
    {
        if (q.CurriculumWeekId.HasValue)
            resources = resources.Where(x => x.CurriculumWeekId == q.CurriculumWeekId.Value);
        if (q.IsPublic.HasValue)
            resources = resources.Where(x => x.IsPublic == q.IsPublic.Value);
        else if (!canViewPrivate)
            resources = resources.Where(x => x.IsPublic);

        // A resource belongs to a week, and the week belongs to an offering: the same relation
        // scope the weeks themselves use, so a course's material is not readable from another
        // course just because the caller can name its week id.
        var scope = context.RelatedOfferingIds(userContext);
        if (scope is not null)
            resources = resources.Where(x => scope.Contains(x.CurriculumWeek.CourseOfferingId));

        // Material of an unpublished week is staff material, like the week itself.
        var teaching = context.TeachingOfferingIds(userContext);
        if (teaching is not null)
            resources = resources.Where(x =>
                x.CurriculumWeek.IsPublished || teaching.Contains(x.CurriculumWeek.CourseOfferingId)
            );

        return resources;
    }
}
