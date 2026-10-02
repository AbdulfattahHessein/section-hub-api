using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.Terms;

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
        var terms = context.Terms.AsQueryable();

        if (query.AcademicYearId.HasValue)
            terms = terms.Where(x => x.AcademicYearId == query.AcademicYearId.Value);
        if (query.TermType.HasValue)
            terms = terms.Where(x => x.TermType == query.TermType.Value);

        return await terms.OrderBy(x => x.StartDate).Select(Selector).ToListAsync(ct);
    }
}
