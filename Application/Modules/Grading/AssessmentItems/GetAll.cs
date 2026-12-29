using System.Linq.Expressions;
using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Grading;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Grading.AssessmentItems;

public sealed class GetAll(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? CourseOfferingId) : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid CourseOfferingId { get; init; }
        public Guid? CurriculumWeekId { get; init; }
        public int? WeekNumber { get; init; }
        public required string Title { get; init; }
        public required AssessmentCategory Category { get; init; }
        public required decimal MaxScore { get; init; }
    };

    public static Expression<Func<AssessmentItem, Response>> Selector =>
        a => new Response
        {
            Id = a.Id,
            CourseOfferingId = a.CourseOfferingId,
            CurriculumWeekId = a.CurriculumWeekId,
            WeekNumber = a.CurriculumWeek == null ? null : a.CurriculumWeek.WeekNumber,
            Title = a.Title,
            Category = a.Category,
            MaxScore = a.MaxScore,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var items = context.AssessmentItems.ApplyFilters(query);

        // Same row scope as the sections listing: an item belongs to an offering, and a caller
        // reaches only the offerings they lead, staff, or are enrolled in. Without this, the
        // optional courseOfferingId was the only thing between a TA and the gradebook structure of
        // every other course in the term.
        var scope = context.RelatedOfferingIds(userContext);
        if (scope is not null)
            items = items.Where(x => scope.Contains(x.CourseOfferingId));

        return await items.OrderBy(x => x.Title).Select(Selector).ToListAsync(ct);
    }
}

file static class Filter
{
    public static IQueryable<AssessmentItem> ApplyFilters(
        this IQueryable<AssessmentItem> items,
        GetAll.Query q
    )
    {
        if (q.CourseOfferingId.HasValue)
            items = items.Where(x => x.CourseOfferingId == q.CourseOfferingId.Value);
        return items;
    }
}
