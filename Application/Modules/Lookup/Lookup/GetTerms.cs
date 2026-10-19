using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Lookup.Lookup;

public sealed class GetTerms(IAppDbContext context)
    : IResultRequestHandler<GetTerms.Query, List<GetTerms.Option>>
{
    public sealed record Query(Guid? AcademicYearId) : IResultRequest<List<Option>>;

    public sealed record Option(
        Guid Id,
        Guid AcademicYearId,
        string AcademicYearName,
        TermType TermType,
        bool IsCurrent
    );

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Terms.Where(x =>
                !query.AcademicYearId.HasValue || x.AcademicYearId == query.AcademicYearId.Value
            )
            .OrderBy(x => x.StartDate)
            .Select(x => new Option(
                x.Id,
                x.AcademicYearId,
                x.AcademicYear.Name,
                x.TermType,
                x.IsCurrent
            ))
            .ToListAsync(ct);
}
