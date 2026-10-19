using System.Linq.Expressions;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.Courses;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(string? SearchTerm, string? Department, int? AcademicLevel)
        : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required string Code { get; init; }
        public required string Title { get; init; }
        public required string Department { get; init; }
        public required int AcademicLevel { get; init; }
        public int OfferingsCount { get; init; }
    };

    public static Expression<Func<Course, Response>> Selector =>
        c => new Response
        {
            Id = c.Id,
            Code = c.Code,
            Title = c.Title,
            Department = c.Department,
            AcademicLevel = c.AcademicLevel,
            OfferingsCount = c.Offerings.Count,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Courses.ApplyFilters(query)
            .OrderBy(x => x.Code)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<Course> ApplyFilters(this IQueryable<Course> query, GetAll.Query q)
    {
        if (q.SearchTerm is not null)
            query = query.SearchBy(q.SearchTerm, x => x.Code, x => x.Title);
        if (q.Department is not null)
            query = query.Where(x => x.Department == q.Department);
        if (q.AcademicLevel.HasValue)
            query = query.Where(x => x.AcademicLevel == q.AcademicLevel.Value);
        return query;
    }
}
