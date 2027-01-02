using System.Linq.Expressions;
using Application.Authentication;
using Application.Common.Academic;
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
        SessionStatus? Status,
        /// <summary>
        /// Only the sessions whose sheet is still waiting for approval: dated before today, not
        /// cancelled, never closed. The same rule the dashboard's counter uses, so the number and
        /// the list behind it cannot disagree.
        /// </summary>
        bool? PendingApproval = null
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

        /// <summary>
        /// The week this session falls in, counted from the term's start date. Null when the
        /// date is outside the term, where a week number would be a fiction (week 14 of 13).
        /// </summary>
        public int? TermWeek { get; init; }

        /// <summary>True when the session's date is before the term starts or after it ends.</summary>
        public bool OutsideTerm { get; init; }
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

        /// <summary>
        /// The delivery state in one word: cancelled, held, pending, rescheduled or upcoming.
        /// <see cref="Status"/> records the schedule and never moves; this is the state a reader
        /// asks about, so no screen has to derive it from two fields and get the rule wrong.
        /// </summary>
        public string AttendanceState { get; init; } = AttendanceStates.Upcoming;

        public string? AttendanceClosedBy_Name { get; init; }
        public string? AttendanceEditReason { get; init; }
        public Guid? MakeupForSessionId { get; init; }
    };

    /// <summary>
    /// The delivery state on a row the selector produced. The list and the single-session read
    /// both call this, so one session cannot answer "held" on one screen and "upcoming" on the
    /// next: the rule lives in <see cref="AttendanceStates"/> and the wiring lives here.
    /// </summary>
    public static Response WithAttendanceState(Response item, DateOnly today) =>
        item with
        {
            AttendanceState = AttendanceStates.Of(
                item.Status,
                item.Date,
                item.AttendanceClosedAt,
                today
            ),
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

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var items = await context
            .ActualSectionSessions.ApplyFilters(query, context, userContext)
            .OrderBy(x => x.Date)
            .ThenBy(x => x.StartTime)
            .Select(Selector)
            .ToListAsync(ct);

        if (items.Count == 0)
            return items;

        // The term's own dates decide the week, so a session dated after the term ends is
        // flagged instead of being given a week number the term does not have.
        var offeringIds = items.Select(x => x.CourseOfferingId).Distinct().ToList();
        var terms = await context
            .CourseOfferings.AsNoTracking()
            .Where(x => offeringIds.Contains(x.Id))
            .Select(x => new
            {
                x.Id,
                x.Term.StartDate,
                x.Term.EndDate,
            })
            .ToListAsync(ct);
        var byOffering = terms.ToDictionary(x => x.Id);
        // The faculty's date: on a UTC host the rows of a list opened just after Cairo midnight
        // read "upcoming" for sessions that had already passed.
        var today = FacultyClock.Today(DateTimeOffset.UtcNow);

        return items
            .Select(item =>
            {
                if (!byOffering.TryGetValue(item.CourseOfferingId, out var term))
                    return WithAttendanceState(item, today);

                var outside = item.Date.ToDateTime(TimeOnly.MinValue) < term.StartDate.Date
                    || item.Date.ToDateTime(TimeOnly.MinValue) > term.EndDate.Date;
                // The same Saturday-to-Friday grid the term calendar draws, so a session's week
                // and the week the content page shows are one number, not two.
                var gridStart = Application.Modules.Academic.TermWeeks.TermCalendar.StartOfWeek(
                    term.StartDate.Date
                );
                var week = (item.Date.DayNumber - DateOnly.FromDateTime(gridStart).DayNumber) / 7 + 1;

                return WithAttendanceState(item, today) with
                {
                    OutsideTerm = outside,
                    TermWeek = outside ? null : week,
                };
            })
            .ToList();
    }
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

        if (q.PendingApproval == true)
        {
            // The same reading the dashboard counter takes, from the faculty's clock: a session
            // dated today is not late until tomorrow there, and the card and its list must not
            // disagree about which day it is.
            var today = FacultyClock.Today(DateTimeOffset.UtcNow);
            sessions = sessions.Where(x =>
                x.AttendanceClosedAt == null
                && x.Status != SessionStatus.Cancelled
                && x.Date < today
            );
        }

        // Relation-based scope: sections I belong to (staff/enrolled/lead) — no role names.
        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null)
            sessions = sessions.Where(x => scope.Contains(x.SectionId));

        return sessions;
    }
}
