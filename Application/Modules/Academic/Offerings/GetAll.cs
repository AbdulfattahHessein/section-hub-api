using System.Linq.Expressions;
using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.Offerings;

public sealed class GetAll(IAppDbContext context, IUserContext userContext)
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
        var offerings = context.CourseOfferings.ApplyFilters(query);

        // Relation-based scope: my courses (leading them or managing their sections) — no role names.
        // Admin: unrestricted. Offerings without sections are visible to their lead only.
        if (!userContext.IsAdmin)
        {
            var me = userContext.UserId;
            var mySectionOfferingIds = context
                .Sections.Where(s => s.Staff.Any(st => st.TA_UserId == me))
                .Select(s => s.CourseOfferingId);
            offerings = offerings.Where(x =>
                x.LeadInstructorId == me || mySectionOfferingIds.Contains(x.Id)
            );
        }

        return await offerings.OrderBy(x => x.Course.Code).Select(Selector).ToListAsync(ct);
    }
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
