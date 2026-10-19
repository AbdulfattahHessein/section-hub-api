using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Students.StudentProfiles;

/// <summary>
/// Student's official weekly timetable (fixed slots) across visible sections, with the primary TA.
/// </summary>
public sealed class GetSchedule(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetSchedule.Query, GetSchedule.Response>
{
    public sealed record Query(Guid StudentId, Guid? TermId) : IResultRequest<Response>;

    public sealed record RowDto(
        Guid Id,
        Guid SectionId,
        string SectionNumber,
        string CourseCode,
        string CourseTitle,
        Guid VenueId,
        string VenueName,
        string? TaName,
        DayOfWeek DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime
    );

    public sealed record Response(IReadOnlyList<RowDto> Schedule);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var scope = await StudentProfileScope.ResolveAsync(
            context,
            userContext,
            query.StudentId,
            query.TermId,
            ct
        );
        if (scope.IsFailed)
            return scope.Error;
        var (_, visible) = scope.Value;

        var sectionIds = visible.Select(e => e.SectionId).ToList();

        var rows = await context
            .SectionScheduleSlots.Where(s => sectionIds.Contains(s.SectionId))
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .Select(s => new RowDto(
                s.Id,
                s.SectionId,
                s.Section.SectionNumber,
                s.Section.CourseOffering.Course.Code,
                s.Section.CourseOffering.Course.Title,
                s.VenueId,
                s.Venue.Name,
                s.Section.Staff.Where(st => st.IsPrimary).Select(st => st.TA.Name).FirstOrDefault(),
                s.DayOfWeek,
                s.StartTime,
                s.EndTime
            ))
            .ToListAsync(ct);

        return new Response(rows);
    }
}
