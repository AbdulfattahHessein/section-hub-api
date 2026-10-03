using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Curriculum;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.CurriculumWeeks;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? CourseOfferingId, bool? IsPublished)
        : IResultRequest<List<Response>>;

    public sealed record ResourceDto(
        Guid Id,
        string Title,
        ResourceType ResourceType,
        string Url,
        TargetAudience TargetAudience
    );

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid CourseOfferingId { get; init; }
        public required int WeekNumber { get; init; }
        public required string Title { get; init; }
        public string? Objectives { get; init; }
        public required bool IsPublished { get; init; }
        public List<ResourceDto> Resources { get; init; } = [];
    };

    public static Expression<Func<CurriculumWeek, Response>> Selector =>
        w => new Response
        {
            Id = w.Id,
            CourseOfferingId = w.CourseOfferingId,
            WeekNumber = w.WeekNumber,
            Title = w.Title,
            Objectives = w.Objectives,
            IsPublished = w.IsPublished,
            Resources = w.Resources.Select(r => new ResourceDto(
                    r.Id,
                    r.Title,
                    r.ResourceType,
                    r.Url,
                    r.TargetAudience
                ))
                .ToList(),
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .CurriculumWeeks.ApplyFilters(query)
            .OrderBy(x => x.WeekNumber)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<CurriculumWeek> ApplyFilters(
        this IQueryable<CurriculumWeek> weeks,
        GetAll.Query q
    )
    {
        if (q.CourseOfferingId.HasValue)
            weeks = weeks.Where(x => x.CourseOfferingId == q.CourseOfferingId.Value);
        if (q.IsPublished.HasValue)
            weeks = weeks.Where(x => x.IsPublished == q.IsPublished.Value);
        return weeks;
    }
}
