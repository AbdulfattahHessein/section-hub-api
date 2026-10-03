using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.Sessions;

public sealed class GetAll(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? SectionId, int? WeekNumber, SessionStatus? Status)
        : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid SectionId { get; init; }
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
    };

    public static Expression<Func<ActualSectionSession, Response>> Selector =>
        s => new Response
        {
            Id = s.Id,
            SectionId = s.SectionId,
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
        if (q.WeekNumber.HasValue)
            sessions = sessions.Where(x => x.WeekNumber == q.WeekNumber.Value);
        if (q.Status.HasValue)
            sessions = sessions.Where(x => x.Status == q.Status.Value);

        if (
            userContext.Roles.Contains(Role.Names.TA)
            && !userContext.Roles.Contains(Role.Names.Admin)
            && !userContext.Roles.Contains(Role.Names.LeadInstructor)
        )
            sessions = sessions.Where(x =>
                x.Section.Staff.Any(s => s.TA_UserId == userContext.UserId)
            );

        // الطالب يرى جلسات سكاشنه المسكن فيها فقط.
        if (
            userContext.Roles.Contains(Role.Names.Student)
            && !userContext.Roles.Contains(Role.Names.Admin)
        )
        {
            var mySections = context.SectionEnrollments
                .Where(e => e.StudentId == userContext.UserId)
                .Select(e => e.SectionId);
            sessions = sessions.Where(x => mySections.Contains(x.SectionId));
        }

        return sessions;
    }
}
