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

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var offerings = context.CourseOfferings.AsQueryable();

        if (query.TermId.HasValue)
            offerings = offerings.Where(x => x.TermId == query.TermId.Value);
        if (query.CourseId.HasValue)
            offerings = offerings.Where(x => x.CourseId == query.CourseId.Value);
        if (query.AcademicYearId.HasValue)
            offerings = offerings.Where(x => x.Term.AcademicYearId == query.AcademicYearId.Value);

        return await offerings
            .OrderBy(x => x.Course.Code)
            .Select(Selector)
            .ToListAsync(ct);
    }
}
