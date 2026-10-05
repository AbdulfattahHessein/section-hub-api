using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sections;

/// <summary>
/// Administrative follow-up: taught sessions/weeks per TA per offering.
/// Counts sessions by who actually taught (EffectiveTA), excluding cancelled
/// ones. Sessions without any attendance record are flagged, not trusted.
/// Non-admins see only offerings they lead or staff (relationship rule).
/// </summary>
public sealed class TeachingLoad(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<TeachingLoad.Query, List<TeachingLoad.RowDto>>
{
    public sealed record Query(Guid? TermId, Guid? CourseOfferingId) : IResultRequest<List<RowDto>>;

    public sealed record RowDto(
        Guid TAId,
        string TAName,
        string TAEmail,
        Guid CourseOfferingId,
        string CourseCode,
        string CourseTitle,
        int SessionsCount,
        int WeeksCount,
        int EmptySessionsCount
    );

    public async Task<Result<List<RowDto>>> Handle(Query query, CancellationToken ct = default)
    {
        var sessions = context.ActualSectionSessions.Where(s =>
            s.Status == SessionStatus.Scheduled
            || s.Status == SessionStatus.Rescheduled
            || s.Status == SessionStatus.Makeup
            || s.Status == SessionStatus.Completed);

        if (query.TermId.HasValue)
            sessions = sessions.Where(s => s.Section.CourseOffering.TermId == query.TermId.Value);
        if (query.CourseOfferingId.HasValue)
            sessions = sessions.Where(s => s.Section.CourseOfferingId == query.CourseOfferingId.Value);

        if (!userContext.IsAdmin)
        {
            var me = userContext.UserId;
            sessions = sessions.Where(s =>
                s.Section.CourseOffering.LeadInstructorId == me
                || s.Section.Staff.Any(st => st.TA_UserId == me));
        }

        var data = await sessions
            .Select(s => new
            {
                SessionId = s.Id,
                TAId = s.EffectiveTA_Id,
                TAName = s.EffectiveTA.Name,
                TAEmail = s.EffectiveTA.Email,
                OfferingId = s.Section.CourseOfferingId,
                Code = s.Section.CourseOffering.Course.Code,
                Title = s.Section.CourseOffering.Course.Title,
                Week = s.WeekNumber,
            })
            .ToListAsync(ct);

        var attendedIds = data.Count == 0
            ? new HashSet<Guid>()
            : (await context.AttendanceRecords
                .Where(a => data.Select(d => d.SessionId).Contains(a.ActualSectionSessionId))
                .Select(a => a.ActualSectionSessionId)
                .Distinct()
                .ToListAsync(ct)).ToHashSet();

        var rows = data
            .GroupBy(d => new
            {
                d.TAId,
                d.TAName,
                d.TAEmail,
                d.OfferingId,
                d.Code,
                d.Title,
            })
            .Select(g => new RowDto(
                g.Key.TAId,
                g.Key.TAName,
                g.Key.TAEmail,
                g.Key.OfferingId,
                g.Key.Code,
                g.Key.Title,
                g.Count(),
                g.Select(x => x.Week).Distinct().Count(),
                g.Count(x => !attendedIds.Contains(x.SessionId))
            ))
            .OrderBy(r => r.CourseCode)
            .ThenBy(r => r.TAName)
            .ToList();

        return rows;
    }
}
