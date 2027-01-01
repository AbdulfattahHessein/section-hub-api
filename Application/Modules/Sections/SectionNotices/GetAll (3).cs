using System.Linq.Expressions;
using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.SectionNotices;

public sealed class GetAll(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? SectionId, Guid? CurriculumWeekId)
        : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid SectionId { get; init; }
        public required string SectionNumber { get; init; }

        /// <summary>Null for a general section announcement.</summary>
        public required Guid? CurriculumWeekId { get; init; }

        /// <summary>Null for a general section announcement.</summary>
        public required int? WeekNumber { get; init; }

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
            WeekNumber = n.CurriculumWeek != null ? n.CurriculumWeek.WeekNumber : (int?)null,
            TA_Id = n.TA_Id,
            TA_Name = n.TA.Name,
            Content = n.Content,
            CreatedAt = n.CreatedAt,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var notices = context.SectionNotices.ApplyFilters(query);

        // An announcement belongs to its own section: the same relation scope every other
        // section read uses (staff of it, enrolled in it, or leading its offering). Without
        // this, naming any section id returned that section's staff announcements.
        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null)
            notices = notices.Where(x => scope.Contains(x.SectionId));

        return await notices
            .OrderByDescending(x => x.CreatedAt)
            .Select(Selector)
            .ToListAsync(ct);
    }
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
