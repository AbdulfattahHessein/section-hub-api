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

        var rows = await offerings
            .OrderBy(x => x.Course.Code)
            .Select(x => new Response
            {
                CourseOfferingId = x.Id,
                CourseCode = x.Course.Code,
                CourseTitle = x.Course.Title,
                TermType = (int)x.Term.TermType,
                TermName = x.Term.AcademicYear.Name,
            })
            .ToListAsync(ct);

        return rows;
    }
}
