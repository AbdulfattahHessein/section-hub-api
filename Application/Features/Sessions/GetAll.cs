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

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var sessions = context.ActualSectionSessions.AsQueryable();

        if (query.SectionId.HasValue)
            sessions = sessions.Where(x => x.SectionId == query.SectionId.Value);
        if (query.WeekNumber.HasValue)
            sessions = sessions.Where(x => x.WeekNumber == query.WeekNumber.Value);
        if (query.Status.HasValue)
            sessions = sessions.Where(x => x.Status == query.Status.Value);

        if (
            userContext.Roles.Contains(Role.Names.TA)
            && !userContext.Roles.Contains(Role.Names.Admin)
            && !userContext.Roles.Contains(Role.Names.LeadInstructor)
        )
            sessions = sessions.Where(x =>
                x.Section.Staff.Any(s => s.TA_UserId == userContext.UserId)
            );

        return await sessions
            .OrderBy(x => x.Date)
            .ThenBy(x => x.StartTime)
            .Select(Selector)
            .ToListAsync(ct);
    }
}
