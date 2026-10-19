using Application.Authentication;
using Application.Common.CQRS;
using Application.Common.Grading;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Students.StudentProfiles;

/// <summary>
/// Student's grade summary per offering across visible sections (item total + bonus + maximum).
/// </summary>
public sealed class GetGrades(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetGrades.Query, GetGrades.Response>
{
    public sealed record Query(Guid StudentId, Guid? TermId) : IResultRequest<Response>;

    public sealed record GradeRowDto(
        Guid CourseOfferingId,
        string CourseCode,
        string CourseTitle,
        IReadOnlyList<string> SectionNumbers,
        decimal Earned,
        decimal Bonus,
        decimal RawTotal,
        decimal CappedTotal,
        decimal MaxScore,
        bool IsCapped
    );

    public sealed record Response(IReadOnlyList<GradeRowDto> Grades);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var scope = await StudentProfileScope.ResolveAsync(
            context,
            userContext,
            query.StudentId,
            query.TermId,
            ct
        );
        if (scope.IsFailed)
            return scope.Error;
        var (_, visible) = scope.Value;

        var offeringIds = visible.Select(e => e.CourseOfferingId).Distinct().ToList();

        var offerings = await context
            .CourseOfferings.Where(o => offeringIds.Contains(o.Id))
            .Select(o => new
            {
                o.Id,
                Code = o.Course.Code,
                Title = o.Course.Title,
                o.YearWorkMaxScore,
            })
            .ToListAsync(ct);

        var earnedByOffering = await context
            .StudentGradeRecords.Where(r =>
                r.StudentId == query.StudentId
                && context.AssessmentItems.Any(i =>
                    i.Id == r.AssessmentItemId && offeringIds.Contains(i.CourseOfferingId)
                )
            )
            .Join(
                context.AssessmentItems,
                r => r.AssessmentItemId,
                i => i.Id,
                (r, i) => new { i.CourseOfferingId, r.Score }
            )
            .GroupBy(x => x.CourseOfferingId)
            .Select(g => new { OfferingId = g.Key, Earned = g.Sum(x => x.Score) })
            .ToListAsync(ct);
        var earnedMap = earnedByOffering.ToDictionary(x => x.OfferingId, x => x.Earned);

        var bonusByOffering = await context
            .StudentBonusRecords.Where(r =>
                r.StudentId == query.StudentId && offeringIds.Contains(r.CourseOfferingId)
            )
            .GroupBy(r => r.CourseOfferingId)
            .Select(g => new { OfferingId = g.Key, Bonus = g.Sum(x => x.Points) })
            .ToListAsync(ct);
        var bonusMap = bonusByOffering.ToDictionary(x => x.OfferingId, x => x.Bonus);

        var rows = offerings
            .OrderBy(o => o.Code)
            .Select(o =>
            {
                var yearWork = new YearWorkScore(
                    earnedMap.GetValueOrDefault(o.Id),
                    bonusMap.GetValueOrDefault(o.Id),
                    o.YearWorkMaxScore
                );
                return new GradeRowDto(
                    o.Id,
                    o.Code,
                    o.Title,
                    visible
                        .Where(v => v.CourseOfferingId == o.Id)
                        .Select(v => v.SectionNumber)
                        .OrderBy(n => n)
                        .ToList(),
                    yearWork.Earned,
                    yearWork.Bonus,
                    yearWork.Raw,
                    yearWork.Capped,
                    o.YearWorkMaxScore,
                    yearWork.IsCapped
                );
            })
            .ToList();

        return new Response(rows);
    }
}
