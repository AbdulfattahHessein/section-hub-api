using Application.Authentication;
using Application.Common.CQRS;
using Application.Common.Grading;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Grading.GradeRecords;

public sealed class GetGradebook(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetGradebook.Query, GetGradebook.Response>
{
    public sealed record Query(Guid CourseOfferingId, Guid? SectionId) : IResultRequest<Response>;

    public sealed record ItemDto(Guid Id, string Title, decimal MaxScore);

    public sealed record RowDto(
        Guid StudentId,
        string Name,
        string? UniversityCode,
        Dictionary<Guid, decimal?> Scores,
        decimal BonusTotal,
        decimal RawTotal,
        decimal CappedTotal
    );

    public sealed record Response(
        decimal YearWorkMaxScore,
        IReadOnlyList<ItemDto> Items,
        IReadOnlyList<RowDto> Rows
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var offering = await context
            .CourseOfferings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == query.CourseOfferingId, ct);
        if (offering is null)
            return CourseOffering.Errors.NotFound(query.CourseOfferingId);

        var enrollments = context.SectionEnrollments.ApplyFilters(query, offering.Id);

        // Relation-based scope — no role names: outside my scope = forbidden,
        // inside my scope without teaching = course level only.
        var related = context.RelatedSectionIds(userContext);
        if (related is not null)
        {
            var offeringSections = context
                .Sections.Where(s => s.CourseOfferingId == offering.Id)
                .Select(s => s.Id);

            if (!await related.Where(id => offeringSections.Contains(id)).AnyAsync(ct))
                return User.Errors.Forbidden();

            enrollments = enrollments.Where(x => related.Contains(x.SectionId));

            var teaching = context.TeachingSectionIds(userContext)!;
            var teachesHere = await teaching
                .Where(t =>
                    offeringSections.Contains(t)
                    && (!query.SectionId.HasValue || t == query.SectionId.Value)
                )
                .AnyAsync(ct);

            if (!teachesHere)
                enrollments = enrollments.Where(x => x.StudentId == userContext.UserId);
        }

        // The sheet's columns follow the categories the course is graded on — quizzes, then lab
        // tasks, then projects — and fall back to the title inside a category. Alphabetical order
        // put «Lab Task 1» before «Quiz 1» and made the paper disagree with the screen.
        // The category is stored as its name, so ordering by the column alone is alphabetical
        // and puts «LabTask» before «Quiz». Rank it the way the course is graded instead.
        var items = await context
            .AssessmentItems.Where(x => x.CourseOfferingId == offering.Id)
            .OrderBy(x =>
                x.Category == AssessmentCategory.Quiz ? 0
                : x.Category == AssessmentCategory.LabTask ? 1
                : x.Category == AssessmentCategory.Project ? 2
                : x.Category == AssessmentCategory.Oral ? 3
                : 4
            )
            .ThenBy(x => x.Title)
            .Select(x => new ItemDto(x.Id, x.Title, x.MaxScore))
            .ToListAsync(ct);

        var itemIds = items.Select(x => x.Id).ToList();
        var studentIds = await enrollments.Select(x => x.StudentId).Distinct().ToListAsync(ct);

        var students = await context
            .Users.Where(x => studentIds.Contains(x.Id))
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.UniversityCode,
            })
            .ToListAsync(ct);

        // Dictionary-based lookups — one pass over each table instead of a
        // linear scan per (student, item) pair, and no entity tracking.
        var scores = await context
            .StudentGradeRecords.AsNoTracking()
            .Where(x => itemIds.Contains(x.AssessmentItemId) && studentIds.Contains(x.StudentId))
            .Select(r => new
            {
                r.StudentId,
                r.AssessmentItemId,
                Score = (decimal?)r.Score,
            })
            .ToListAsync(ct);

        var scoreMap = scores.ToDictionary(r => (r.StudentId, r.AssessmentItemId), r => r.Score);

        var bonusTotals = (
            await context
                .StudentBonusRecords.AsNoTracking()
                .Where(x => x.CourseOfferingId == offering.Id && studentIds.Contains(x.StudentId))
                .Select(b => new { b.StudentId, b.Points })
                .ToListAsync(ct)
        )
            .GroupBy(b => b.StudentId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Points));

        var rows = students
            .Select(s =>
            {
                var map = items.ToDictionary(
                    i => i.Id,
                    i => scoreMap.GetValueOrDefault((s.Id, i.Id))
                );
                var yearWork = new YearWorkScore(
                    Earned: map.Values.Sum(v => v ?? 0),
                    Bonus: bonusTotals.GetValueOrDefault(s.Id),
                    Max: offering.YearWorkMaxScore
                );
                return new RowDto(
                    s.Id,
                    s.Name,
                    s.UniversityCode,
                    map,
                    yearWork.Bonus,
                    yearWork.Raw,
                    yearWork.Capped
                );
            })
            .ToList();

        return new Response(offering.YearWorkMaxScore, items, rows);
    }
}

file static class Filter
{
    public static IQueryable<SectionEnrollment> ApplyFilters(
        this IQueryable<SectionEnrollment> enrollments,
        GetGradebook.Query q,
        Guid offeringId
    )
    {
        enrollments = enrollments.Where(x => x.Section.CourseOfferingId == offeringId);

        if (q.SectionId.HasValue)
            enrollments = enrollments.Where(x => x.SectionId == q.SectionId.Value);

        return enrollments;
    }
}
