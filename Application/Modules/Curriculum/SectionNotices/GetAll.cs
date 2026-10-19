using System.Linq.Expressions;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.SectionNotices;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? SectionId, Guid? CurriculumWeekId)
        : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid SectionId { get; init; }
        public required string SectionNumber { get; init; }
        public required Guid CurriculumWeekId { get; init; }
        public required int WeekNumber { get; init; }
        public required Guid TA_Id { get; init; }
        public required string TA_Name { get; init; }
        public required string Content { get; init; }
        public required DateTimeOffset CreatedAt { get; init; }
    };

    public static Expression<Func<SectionNotice, Response>> Selector =>
        n => new Response
        {
            Id = n.Id,
            SectionId = n.SectionId,
            SectionNumber = n.Section.SectionNumber,
            CurriculumWeekId = n.CurriculumWeekId,
            WeekNumber = n.CurriculumWeek.WeekNumber,
            TA_Id = n.TA_Id,
            TA_Name = n.TA.Name,
            Content = n.Content,
            CreatedAt = n.CreatedAt,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .SectionNotices.ApplyFilters(query)
            .OrderByDescending(x => x.CreatedAt)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<SectionNotice> ApplyFilters(
        this IQueryable<SectionNotice> notices,
        GetAll.Query q
    )
    {
        if (q.SectionId.HasValue)
            notices = notices.Where(x => x.SectionId == q.SectionId.Value);
        if (q.CurriculumWeekId.HasValue)
            notices = notices.Where(x => x.CurriculumWeekId == q.CurriculumWeekId.Value);
        return notices;
    }
}
