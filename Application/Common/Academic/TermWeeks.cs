using Application.Database;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Common.Academic;

/// <summary>
/// One place to answer "how many teaching weeks does this term have", because
/// every absence figure in the app is measured against it: the student's card,
/// the warning banner, the flagged list and the attendance sheet header must
/// agree, so they all come through here.
/// </summary>
public static class TermWeeks
{
    public static async Task<int> ForTermAsync(
        this IAppDbContext context,
        Guid termId,
        CancellationToken ct = default
    )
    {
        var term = await context
            .Terms.AsNoTracking()
            .Where(x => x.Id == termId)
            .Select(x => new { x.StartDate, x.EndDate })
            .FirstOrDefaultAsync(ct);
        if (term is null) return 0;

        var typed = await context
            .TermWeeks.AsNoTracking()
            .Where(x => x.TermId == termId)
            .Select(x => new { x.WeekNumber, x.Type })
            .ToListAsync(ct);

        return Modules.Academic.TermWeeks.TermCalendar.TeachingWeeks(
            term.StartDate,
            term.EndDate,
            typed.Select(x => (x.WeekNumber, x.Type))
        );
    }

    /// <summary>
    /// The teaching weeks behind a set of sections, resolved through their
    /// offerings' term. Several terms collapse to the largest count only when the
    /// sections really span terms; in practice a student's sections sit in one.
    /// </summary>
    public static async Task<int> ForSectionsAsync(
        this IAppDbContext context,
        IReadOnlyCollection<Guid> sectionIds,
        CancellationToken ct = default
    )
    {
        if (sectionIds.Count == 0) return 0;

        var termIds = await context
            .Sections.AsNoTracking()
            .Where(s => sectionIds.Contains(s.Id))
            .Select(s => s.CourseOffering.TermId)
            .Distinct()
            .ToListAsync(ct);

        var counts = new List<int>(termIds.Count);
        foreach (var termId in termIds) counts.Add(await context.ForTermAsync(termId, ct));
        return counts.Count == 0 ? 0 : counts.Max();
    }

    /// <summary>
    /// Absence as a share of the term's teaching weeks. Zero teaching weeks (a term
    /// with no dates yet) falls back to the sessions marked so far, so the figure
    /// never divides by nothing.
    /// </summary>
    public static int AbsencePercent(int absent, int teachingWeeks, int marked)
    {
        if (teachingWeeks <= 0) return (int)Math.Round(Attendance.AttendancePolicy.AbsencePercent(absent, marked));
        return Math.Clamp((int)Math.Round(absent * 100.0 / teachingWeeks), 0, 100);
    }
}
