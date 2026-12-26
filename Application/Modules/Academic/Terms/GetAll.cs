using System.Linq.Expressions;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.Terms;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? AcademicYearId, TermType? TermType)
        : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid AcademicYearId { get; init; }
        public required string AcademicYearName { get; init; }
        public required TermType TermType { get; init; }
        public required DateTimeOffset StartDate { get; init; }
        public required DateTimeOffset EndDate { get; init; }
        public required bool IsCurrent { get; init; }
        public int OfferingsCount { get; init; }

        /// <summary>Weeks generated from the term's own dates.</summary>
        public int TotalWeeks { get; set; }

        /// <summary>Weeks that count toward the absence denominator.</summary>
        public int TeachingWeeks { get; set; }
    };

    public static Expression<Func<Term, Response>> Selector =>
        t => new Response
        {
            Id = t.Id,
            AcademicYearId = t.AcademicYearId,
            AcademicYearName = t.AcademicYear.Name,
            TermType = t.TermType,
            StartDate = t.StartDate,
            EndDate = t.EndDate,
            IsCurrent = t.IsCurrent,
            OfferingsCount = t.Offerings.Count,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var terms = await context
            .Terms.ApplyFilters(query)
            .OrderBy(x => x.StartDate)
            .Select(Selector)
            .ToListAsync(ct);

        // The week counts are derived, not stored: the list shows them so an
        // administrator can see at a glance how long each term runs and how many
        // of its weeks actually count toward the absence percentage.
        var termIds = terms.Select(t => t.Id).ToList();
        var typed = await context
            .TermWeeks.AsNoTracking()
            .Where(x => termIds.Contains(x.TermId))
            .Select(x => new { x.TermId, x.WeekNumber, x.Type })
            .ToListAsync(ct);

        foreach (var term in terms)
        {
            var overrides = typed
                .Where(x => x.TermId == term.Id)
                .Select(x => (x.WeekNumber, x.Type));
            term.TotalWeeks = TermWeeks.TermCalendar.Weeks(term.StartDate, term.EndDate).Count;
            term.TeachingWeeks = TermWeeks.TermCalendar.TeachingWeeks(
                term.StartDate,
                term.EndDate,
                overrides
            );
        }

        return terms;
    }
}

file static class Filter
{
    public static IQueryable<Term> ApplyFilters(this IQueryable<Term> terms, GetAll.Query q)
    {
        if (q.AcademicYearId.HasValue)
            terms = terms.Where(x => x.AcademicYearId == q.AcademicYearId.Value);
        if (q.TermType.HasValue)
            terms = terms.Where(x => x.TermType == q.TermType.Value);
        return terms;
    }
}
