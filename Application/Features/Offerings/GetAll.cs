using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.Offerings;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? TermId, Guid? CourseId, Guid? AcademicYearId)
        : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid CourseId { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required Guid TermId { get; init; }
        public required TermType TermType { get; init; }
        public required string AcademicYearName { get; init; }
        public required Guid LeadInstructorId { get; init; }
        public required string LeadInstructorName { get; init; }
        public required decimal YearWorkMaxScore { get; init; }
    };

    public static Expression<Func<CourseOffering, Response>> Selector =>
        o => new Response
        {
            Id = o.Id,
            CourseId = o.CourseId,
            CourseCode = o.Course.Code,
            CourseTitle = o.Course.Title,
            TermId = o.TermId,
            TermType = o.Term.TermType,
            AcademicYearName = o.Term.AcademicYear.Name,
            LeadInstructorId = o.LeadInstructorId,
            LeadInstructorName = o.LeadInstructor.Name,
            YearWorkMaxScore = o.YearWorkMaxScore,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .CourseOfferings.ApplyFilters(query)
            .OrderBy(x => x.Course.Code)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<CourseOffering> ApplyFilters(
        this IQueryable<CourseOffering> offerings,
        GetAll.Query q
    )
    {
        if (q.TermId.HasValue)
            offerings = offerings.Where(x => x.TermId == q.TermId.Value);
        if (q.CourseId.HasValue)
            offerings = offerings.Where(x => x.CourseId == q.CourseId.Value);
        if (q.AcademicYearId.HasValue)
            offerings = offerings.Where(x => x.Term.AcademicYearId == q.AcademicYearId.Value);
        return offerings;
    }
}
