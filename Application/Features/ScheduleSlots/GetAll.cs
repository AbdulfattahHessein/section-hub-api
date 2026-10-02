using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.ScheduleSlots;

public sealed class GetAll(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? SectionId) : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid SectionId { get; init; }
        public required string SectionNumber { get; init; }
        public required Guid VenueId { get; init; }
        public required string VenueName { get; init; }
        public required DayOfWeek DayOfWeek { get; init; }
        public required TimeOnly StartTime { get; init; }
        public required TimeOnly EndTime { get; init; }
    };

    public static Expression<Func<SectionScheduleSlot, Response>> Selector =>
        s => new Response
        {
            Id = s.Id,
            SectionId = s.SectionId,
            SectionNumber = s.Section.SectionNumber,
            VenueId = s.VenueId,
            VenueName = s.Venue.Name,
            DayOfWeek = s.DayOfWeek,
            StartTime = s.StartTime,
            EndTime = s.EndTime,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var slots = context.SectionScheduleSlots.AsQueryable();

        if (query.SectionId.HasValue)
            slots = slots.Where(x => x.SectionId == query.SectionId.Value);

        if (
            userContext.Roles.Contains(Role.Names.TA)
            && !userContext.Roles.Contains(Role.Names.Admin)
            && !userContext.Roles.Contains(Role.Names.LeadInstructor)
        )
            slots = slots.Where(x => x.Section.Staff.Any(s => s.TA_UserId == userContext.UserId));

        return await slots
            .OrderBy(x => x.DayOfWeek)
            .ThenBy(x => x.StartTime)
            .Select(Selector)
            .ToListAsync(ct);
    }
}
