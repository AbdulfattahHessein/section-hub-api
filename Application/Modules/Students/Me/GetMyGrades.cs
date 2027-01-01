using Application.Authentication;
using Application.Common.CQRS;
using Application.Common.Grading;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Students.Me;

/// <summary>
/// Every grade this student has, grouped by the course it belongs to.
/// </summary>
/// <remarks>
/// The student's own transcript, read from the same records and the same clamping rule
/// (<see cref="YearWorkScore"/>) the gradebook and the printed transcript use, so the three can
/// never disagree. It is the student-side answer to the staff sheet: one row set per enrolled
/// course, and nothing about any other student.
/// </remarks>
public sealed class GetMyGrades(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetMyGrades.Query, List<GetMyGrades.Response>>
{
    public sealed record Query : IResultRequest<List<Response>>;

    public sealed record ItemDto(Guid AssessmentItemId, string Title, decimal MaxScore, decimal? Score);

    public sealed record BonusDto(Guid Id, decimal Points, string Reason, DateTimeOffset AwardedAt);

    public sealed record Response(
        Guid CourseOfferingId,
        string CourseCode,
        string CourseTitle,
        decimal YearWorkMaxScore,
        IReadOnlyList<ItemDto> Items,
        IReadOnlyList<BonusDto> Bonuses,
        decimal RawTotal,
        decimal CappedTotal,
        bool IsCapped
    );

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;

        var offerings = await context
            .SectionEnrollments.AsNoTracking()
            .Where(e => e.StudentId == me)
            .Select(e => new
            {
                OfferingId = e.Section.CourseOfferingId,
                Code = e.Section.CourseOffering.Course.Code,
                Title = e.Section.CourseOffering.Course.Title,
                Max = e.Section.CourseOffering.YearWorkMaxScore,
            })
            .Distinct()
            .ToListAsync(ct);

        if (offerings.Count == 0)
            return new List<Response>();

        var offeringIds = offerings.Select(o => o.OfferingId).ToList();

        var items = await context
            .AssessmentItems.AsNoTracking()
            .Where(i => offeringIds.Contains(i.CourseOfferingId))
            .OrderBy(i => i.Title)
            .Select(i => new
            {
                i.Id,
                i.CourseOfferingId,
                i.Title,
                i.MaxScore,
            })
            .ToListAsync(ct);

        var scores = await context
            .StudentGradeRecords.AsNoTracking()
            .Where(r =>
                r.StudentId == me && offeringIds.Contains(r.AssessmentItem.CourseOfferingId)
            )
            .Select(r => new
            {
                r.AssessmentItemId,
                r.AssessmentItem.CourseOfferingId,
                r.Score,
            })
            .ToListAsync(ct);

        var bonuses = await context
            .StudentBonusRecords.AsNoTracking()
            .Where(b => b.StudentId == me && offeringIds.Contains(b.CourseOfferingId))
            .Select(b => new
            {
                b.Id,
                b.CourseOfferingId,
                b.Points,
                b.Reason,
                b.CreatedAt,
            })
            .ToListAsync(ct);

        var rows = new List<Response>(offerings.Count);

        foreach (var offering in offerings)
        {
            var mine = items
                .Where(i => i.CourseOfferingId == offering.OfferingId)
                .Select(i => new ItemDto(
                    i.Id,
                    i.Title,
                    i.MaxScore,
                    scores.FirstOrDefault(s =>
                            s.AssessmentItemId == i.Id && s.CourseOfferingId == offering.OfferingId
                        )
                        ?.Score
                ))
                .ToList();

            var awarded = bonuses
                .Where(b => b.CourseOfferingId == offering.OfferingId)
                .Select(b => new BonusDto(b.Id, b.Points, b.Reason, b.CreatedAt))
                .ToList();

            var yearWork = new YearWorkScore(
                Earned: mine.Sum(i => i.Score ?? 0),
                Bonus: awarded.Sum(b => b.Points),
                Max: offering.Max
            );

            rows.Add(
                new Response(
                    offering.OfferingId,
                    offering.Code,
                    offering.Title,
                    offering.Max,
                    mine,
                    awarded,
                    yearWork.Raw,
                    yearWork.Capped,
                    yearWork.IsCapped
                )
            );
        }

        return rows.OrderBy(r => r.CourseCode).ToList();
    }
}
