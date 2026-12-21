using System.Linq.Expressions;
using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sessions;

public sealed class GetAll(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(
        Guid? SectionId,
        Guid? TermId,
        int? WeekNumber,
        SessionStatus? Status
    ) : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid SectionId { get; init; }
        public required Guid CourseOfferingId { get; init; }
        public required string SectionNumber { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required int WeekNumber { get; init; }
        public required Guid VenueId { get; init; }
        public required string VenueName { get; init; }
        public required DateOnly Date { get; init; }
        public required TimeOnly StartTime { get; init; }
        public required TimeOnly EndTime { get; init; }
        public required Guid EffectiveTA_Id { get; init; }
        public required string EffectiveTA_Name { get; init; }
        public required SessionStatus Status { get; init; }
        public string? ChangeReason { get; init; }
        public DateTimeOffset? AttendanceClosedAt { get; init; }
        public string? AttendanceClosedBy_Name { get; init; }
        public string? AttendanceEditReason { get; init; }
        public Guid? MakeupForSessionId { get; init; }
    };

    public static Expression<Func<ActualSectionSession, Response>> Selector =>
        s => new Response
        {
            Id = s.Id,
            SectionId = s.SectionId,
            CourseOfferingId = s.Section.CourseOfferingId,
            SectionNumber = s.Section.SectionNumber,
            CourseCode = s.Section.CourseOffering.Course.Code,
            CourseTitle = s.Section.CourseOffering.Course.Title,
            WeekNumber = s.WeekNumber,
            VenueId = s.VenueId,
            VenueName = s.Venue.Name,
            Date = s.Date,
            StartTime = s.StartTime,
            EndTime = s.EndTime,
            EffectiveTA_Id = s.EffectiveTA_Id,
            EffectiveTA_Name = s.EffectiveTA.Name,
            Status = s.Status,
            ChangeReason = s.ChangeReason,
            AttendanceClosedAt = s.AttendanceClosedAt,
            AttendanceClosedBy_Name =
                s.AttendanceClosedBy != null ? s.AttendanceClosedBy.Name : null,
            AttendanceEditReason = s.AttendanceEditReason,
            MakeupForSessionId = s.MakeupForSessionId,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .ActualSectionSessions.ApplyFilters(query, context, userContext)
            .OrderBy(x => x.Date)
            .ThenBy(x => x.StartTime)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<ActualSectionSession> ApplyFilters(
        this IQueryable<ActualSectionSession> sessions,
        GetAll.Query q,
        IAppDbContext context,
        IUserContext userContext
    )
    {
        if (q.SectionId.HasValue)
            sessions = sessions.Where(x => x.SectionId == q.SectionId.Value);
        if (q.TermId.HasValue)
            sessions = sessions.Where(x => x.Section.CourseOffering.TermId == q.TermId.Value);
        if (q.WeekNumber.HasValue)
            sessions = sessions.Where(x => x.WeekNumber == q.WeekNumber.Value);
        if (q.Status.HasValue)
            sessions = sessions.Where(x => x.Status == q.Status.Value);

        // Relation-based scope: sections I belong to (staff/enrolled/lead) — no role names.
        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null)
            sessions = sessions.Where(x => scope.Contains(x.SectionId));

        return sessions;
    }
}
