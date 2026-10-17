using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.GradeRecords;

public sealed class GetTranscript(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetTranscript.Query, GetTranscript.Response>
{
    public sealed record Query(Guid CourseOfferingId, Guid StudentId) : IResultRequest<Response>;

    public sealed record GradeDto(
        Guid AssessmentItemId,
        string Title,
        decimal MaxScore,
        decimal? Score,
        string? Notes
    );

    public sealed record BonusDto(Guid Id, decimal Points, string Reason, DateTimeOffset AwardedAt);

    public sealed record Response(
        Guid StudentId,
        decimal YearWorkMaxScore,
        IReadOnlyList<GradeDto> Grades,
        IReadOnlyList<BonusDto> Bonuses,
        decimal GradesTotal,
        decimal BonusTotal,
        decimal RawTotal,
        decimal CappedTotal,
        bool IsCapped
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var offering = await context.CourseOfferings.SingleOrDefaultAsync(
            x => x.Id == query.CourseOfferingId,
            ct
        );
        if (offering is null)
            return CourseOffering.Errors.NotFound(query.CourseOfferingId);

        // Own transcript: always allowed. Otherwise teaching/lead in the student's section of the same offering — no role names.
        if (query.StudentId != userContext.UserId)
        {
            var teaching = context.TeachingSectionIds(userContext);
            if (teaching is not null)
            {
                var allowed = await context.SectionEnrollments.AnyAsync(
                    x =>
                        x.StudentId == query.StudentId
                        && x.Section.CourseOfferingId == offering.Id
                        && teaching.Contains(x.SectionId),
                    ct
                );
                if (!allowed)
                    return User.Errors.Forbidden();
            }
        }

        var items = await context
            .AssessmentItems.Where(x => x.CourseOfferingId == offering.Id)
            .OrderBy(x => x.Title)
            .ToListAsync(ct);

        var scores = await context
            .StudentGradeRecords.Where(x =>
                x.StudentId == query.StudentId
                && items.Select(i => i.Id).Contains(x.AssessmentItemId)
            )
            .ToDictionaryAsync(x => x.AssessmentItemId, ct);

        var bonuses = await context
            .StudentBonusRecords.Where(x =>
                x.StudentId == query.StudentId && x.CourseOfferingId == offering.Id
            )
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new BonusDto(x.Id, x.Points, x.Reason, x.CreatedAt))
            .ToListAsync(ct);

        var grades = items
            .Select(i =>
            {
                scores.TryGetValue(i.Id, out var r);
                return new GradeDto(i.Id, i.Title, i.MaxScore, r?.Score, r?.Notes);
            })
            .ToList();

        var gradesTotal = grades.Sum(g => g.Score ?? 0);
        var bonusTotal = bonuses.Sum(b => b.Points);
        var raw = gradesTotal + bonusTotal;
        var capped = Math.Min(raw, offering.YearWorkMaxScore);

        return new Response(
            query.StudentId,
            offering.YearWorkMaxScore,
            grades,
            bonuses,
            gradesTotal,
            bonusTotal,
            raw,
            capped,
            raw > offering.YearWorkMaxScore
        );
    }
}
