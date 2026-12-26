using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.TermWeeks;

/// <summary>
/// The term's weeks with their type: generated from the term dates, merged with
/// whatever types have been set. Nothing here renumbers anything.
/// </summary>
public sealed class GetTermWeeks(IAppDbContext context)
    : IResultRequestHandler<GetTermWeeks.Query, List<GetTermWeeks.Response>>
{
    public sealed record Query(Guid TermId) : IResultRequest<List<Response>>;

    public sealed record Response(
        int WeekNumber,
        DateTimeOffset StartDate,
        DateTimeOffset EndDate,
        TermWeekType Type,
        bool IsTeaching
    );

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var term = await context.Terms.FirstOrDefaultAsync(x => x.Id == query.TermId, ct);
        if (term is null) return Term.Errors.NotFound(query.TermId);

        var typed = await context
            .TermWeeks.Where(x => x.TermId == query.TermId)
            .Select(x => new { x.WeekNumber, x.Type })
            .ToListAsync(ct);
        var byNumber = typed.ToDictionary(x => x.WeekNumber, x => x.Type);

        return TermCalendar
            .Weeks(term.StartDate, term.EndDate)
            .Select(w =>
            {
                var type = byNumber.TryGetValue(w.Number, out var t) ? t : TermWeekType.Teaching;
                return new Response(w.Number, w.Start, w.End, type, type.IsTeaching());
            })
            .ToList();
    }
}
