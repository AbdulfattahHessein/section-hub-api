using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.GradeRecords;

public sealed class GetGradebook(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetGradebook.Query, GetGradebook.Response>
{
    public sealed record Query(Guid CourseOfferingId, Guid? SectionId)
        : IResultRequest<Response>;

    public sealed record ItemDto(Guid Id, string Title, decimal MaxScore);

    public sealed record RowDto(
        Guid StudentId,
        string Name,
        string? UniversityCode,
        Dictionary<Guid, decimal?> Scores,
        decimal BonusTotal,
        decimal RawTotal,
        decimal CappedTotal
    );

    public sealed record Response(
        decimal YearWorkMaxScore,
        IReadOnlyList<ItemDto> Items,
        IReadOnlyList<RowDto> Rows
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var offering = await context.CourseOfferings.SingleOrDefaultAsync(
            x => x.Id == query.CourseOfferingId,
            ct
        );
        if (offering is null)
            return CourseOffering.Errors.NotFound(query.CourseOfferingId);

        if (
            userContext.Roles.Contains(Role.Names.LeadInstructor)
            && !userContext.Roles.Contains(Role.Names.Admin)
            && offering.LeadInstructorId != userContext.UserId
        )
            return User.Errors.Forbidden();

        var enrollments = context.SectionEnrollments.ApplyFilters(query, offering.Id, userContext);

        // المعيد يرى سكاشنه فقط.
        if (
            userContext.Roles.Contains(Role.Names.TA)
            && !userContext.Roles.Contains(Role.Names.Admin)
        )
        {
            var mySectionIds = await context
                .SectionStaff.Where(x => x.TA_UserId == userContext.UserId)
                .Select(x => x.SectionId)
                .ToListAsync(ct);

            if (query.SectionId.HasValue && !mySectionIds.Contains(query.SectionId.Value))
                return User.Errors.Forbidden();

            enrollments = enrollments.ApplyTaScope(mySectionIds);
        }

        var items = await context
            .AssessmentItems.Where(x => x.CourseOfferingId == offering.Id)
            .OrderBy(x => x.Title)
            .Select(x => new ItemDto(x.Id, x.Title, x.MaxScore))
            .ToListAsync(ct);

        var itemIds = items.Select(x => x.Id).ToList();
        var studentIds = await enrollments.Select(x => x.StudentId).Distinct().ToListAsync(ct);

        var students = await context
            .Users.Where(x => studentIds.Contains(x.Id))
            .OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.UniversityCode })
            .ToListAsync(ct);

        var scores = await context
            .StudentGradeRecords.Where(x =>
                itemIds.Contains(x.AssessmentItemId) && studentIds.Contains(x.StudentId)
            )
            .ToListAsync(ct);

        var bonuses = await context
            .StudentBonusRecords.Where(x =>
                x.CourseOfferingId == offering.Id && studentIds.Contains(x.StudentId)
            )
            .ToListAsync(ct);

        var rows = students
            .Select(s =>
            {
                var map = items.ToDictionary(
                    i => i.Id,
                    i => scores
                        .SingleOrDefault(r => r.AssessmentItemId == i.Id && r.StudentId == s.Id)
                        ?.Score
                );
                var bonusTotal = bonuses.Where(b => b.StudentId == s.Id).Sum(b => b.Points);
                var raw = map.Values.Sum(v => v ?? 0) + bonusTotal;
                return new RowDto(
                    s.Id,
                    s.Name,
                    s.UniversityCode,
                    map,
                    bonusTotal,
                    raw,
                    Math.Min(raw, offering.YearWorkMaxScore)
                );
            })
            .ToList();

        return new Response(offering.YearWorkMaxScore, items, rows);
    }
}

file static class Filter
{
    public static IQueryable<SectionEnrollment> ApplyFilters(
        this IQueryable<SectionEnrollment> enrollments,
        GetGradebook.Query q,
        Guid offeringId,
        IUserContext userContext
    )
    {
        enrollments = enrollments.Where(x => x.Section.CourseOfferingId == offeringId);

        if (q.SectionId.HasValue)
            enrollments = enrollments.Where(x => x.SectionId == q.SectionId.Value);

        // الطالب يرى صفه فقط.
        if (
            userContext.Roles.Contains(Role.Names.Student)
            && !userContext.Roles.Contains(Role.Names.Admin)
        )
            enrollments = enrollments.Where(x => x.StudentId == userContext.UserId);

        return enrollments;
    }

    public static IQueryable<SectionEnrollment> ApplyTaScope(
        this IQueryable<SectionEnrollment> enrollments,
        List<Guid> sectionIds
    ) => enrollments.Where(x => sectionIds.Contains(x.SectionId));
}
