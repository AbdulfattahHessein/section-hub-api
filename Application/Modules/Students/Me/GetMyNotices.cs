using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Students.Me;

/// <summary>
/// The announcements this student can read: their own sections' notices, newest first.
/// </summary>
/// <remarks>
/// Two kinds live in one table — a general section announcement (no week) and a note tied to a
/// week — and a student's page shows both, so one call returns both. Each row carries the section
/// and the course it belongs to, because a student sits in six sections and "S1" alone does not
/// say which course it came from.
///
/// A note written on a week that is still a draft stays with the staff who wrote it: the week's
/// own publication rule applies to its notices too, or an unpublished week would leak through the
/// announcement block.
///
/// No paging: the block is the latest announcements, not an archive, so a capped list is the
/// honest shape. The cap defaults to 50 and cannot exceed 200.
/// </remarks>
public sealed class GetMyNotices(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetMyNotices.Query, List<GetMyNotices.Response>>
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    public sealed record Query(int? Limit) : IResultRequest<List<Response>>;

    public sealed record Response(
        Guid Id,
        Guid SectionId,
        string SectionNumber,
        string CourseCode,
        string CourseTitle,
        Guid? CurriculumWeekId,
        int? WeekNumber,
        string TaName,
        string Content,
        DateTimeOffset CreatedAt
    );

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;
        var limit = Math.Clamp(query.Limit ?? DefaultLimit, 1, MaxLimit);

        // Strictly the sections the caller is enrolled in: nothing here can widen it.
        var sections = context
            .SectionEnrollments.Where(e => e.StudentId == me)
            .Select(e => e.SectionId);

        return await context
            .SectionNotices.Where(n =>
                sections.Contains(n.SectionId)
                && (n.CurriculumWeekId == null || n.CurriculumWeek!.IsPublished)
            )
            .OrderByDescending(n => n.CreatedAt)
            .Take(limit)
            .Select(n => new Response(
                n.Id,
                n.SectionId,
                n.Section.SectionNumber,
                n.Section.CourseOffering.Course.Code,
                n.Section.CourseOffering.Course.Title,
                n.CurriculumWeekId,
                n.CurriculumWeek != null ? n.CurriculumWeek.WeekNumber : (int?)null,
                n.TA.Name,
                n.Content,
                n.CreatedAt
            ))
            .ToListAsync(ct);
    }
}
