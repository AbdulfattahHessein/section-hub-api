using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Grading;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.AssessmentItems;

public sealed class GetAll(IAppDbContext context)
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
        var items = context.AssessmentItems.AsQueryable();

        if (query.CourseOfferingId.HasValue)
            items = items.Where(x => x.CourseOfferingId == query.CourseOfferingId.Value);

        return await items.OrderBy(x => x.Title).Select(Selector).ToListAsync(ct);
    }
}
