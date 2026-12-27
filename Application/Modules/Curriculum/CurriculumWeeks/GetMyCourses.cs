using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumWeeks;

/// <summary>
/// The courses this reader is part of, for the content page's own picker. A student cannot read
/// the faculty's offering list, so the picker asks for their courses instead — the same scope the
/// weeks themselves are filtered by, which keeps the picker and the content in step.
/// </summary>
public sealed class GetMyCourses(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetMyCourses.Query, List<GetMyCourses.Response>>
{
    public sealed record Query : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid CourseOfferingId { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required int TermType { get; init; }
        public required string TermName { get; init; }
    }

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var offerings = context.CourseOfferings.AsNoTracking();

        var scope = context.RelatedOfferingIds(userContext);
        if (scope is not null)
            offerings = offerings.Where(x => scope.Contains(x.Id));

        // Materialise first, map after: the enum-to-int cast and the year name are not worth
        // asking the SQL translator to guess at, and a failure here is a 500 on a student's page.
        var rows = await offerings
            .OrderBy(x => x.Course.Code)
            .Select(x => new
            {
                CourseOfferingId = x.Id,
                CourseCode = x.Course.Code,
                CourseTitle = x.Course.Title,
                x.Term.TermType,
                YearName = x.Term.AcademicYear.Name,
            })
            .ToListAsync(ct);

        var response = rows
            .Select(x => new Response
            {
                CourseOfferingId = x.CourseOfferingId,
                CourseCode = x.CourseCode,
                CourseTitle = x.CourseTitle,
                TermType = (int)x.TermType,
                TermName = x.YearName,
            })
            .ToList();

        return response;
    }
}
