using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.CalendarExceptions;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? TermId) : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid TermId { get; init; }
        public required DateOnly Date { get; init; }
        public required string Reason { get; init; }
        public required CalendarExceptionScope Scope { get; init; }
    };

    public static Expression<Func<AcademicCalendarException, Response>> Selector =>
        e => new Response
        {
            Id = e.Id,
            TermId = e.TermId,
            Date = e.Date,
            Reason = e.Reason,
            Scope = e.Scope,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .AcademicCalendarExceptions.ApplyFilters(query)
            .OrderBy(x => x.Date)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<AcademicCalendarException> ApplyFilters(
        this IQueryable<AcademicCalendarException> exceptions,
        GetAll.Query q
    )
    {
        if (q.TermId.HasValue)
            exceptions = exceptions.Where(x => x.TermId == q.TermId.Value);
        return exceptions;
    }
}
