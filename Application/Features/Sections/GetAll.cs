using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.Sections;

public sealed class GetAll(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? CourseOfferingId) : IResultRequest<List<Response>>;

    public sealed record StaffDto(Guid TA_UserId, string TA_Name, bool IsPrimary);

    public sealed record SlotDto(Guid VenueId, string VenueName, DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid CourseOfferingId { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required string SectionNumber { get; init; }
        public required int MaxCapacity { get; init; }
        public List<StaffDto> Staff { get; init; } = [];
        public List<SlotDto> Slots { get; init; } = [];
        public int ScheduleSlotsCount { get; init; }
    };

    public static Expression<Func<Section, Response>> Selector =>
        s => new Response
        {
            Id = s.Id,
            CourseOfferingId = s.CourseOfferingId,
            CourseCode = s.CourseOffering.Course.Code,
            CourseTitle = s.CourseOffering.Course.Title,
            SectionNumber = s.SectionNumber,
            MaxCapacity = s.MaxCapacity,
            Staff = s.Staff.Select(st => new StaffDto(st.TA_UserId, st.TA.Name, st.IsPrimary))
                .ToList(),
            Slots = s.ScheduleSlots
                .OrderBy(sl => sl.DayOfWeek)
                .ThenBy(sl => sl.StartTime)
                .Select(sl => new SlotDto(sl.VenueId, sl.Venue.Name, sl.DayOfWeek, sl.StartTime, sl.EndTime))
                .ToList(),
            ScheduleSlotsCount = s.ScheduleSlots.Count,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Sections.ApplyFilters(query, userContext)
            .OrderBy(x => x.SectionNumber)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<Section> ApplyFilters(
        this IQueryable<Section> sections,
        GetAll.Query q,
        IUserContext userContext
    )
    {
        if (q.CourseOfferingId.HasValue)
            sections = sections.Where(x => x.CourseOfferingId == q.CourseOfferingId.Value);

        // المعيد يرى سكاشنه فقط.
        if (
            userContext.Roles.Contains(Role.Names.TA)
            && !userContext.Roles.Contains(Role.Names.Admin)
            && !userContext.Roles.Contains(Role.Names.LeadInstructor)
        )
            sections = sections.Where(x => x.Staff.Any(s => s.TA_UserId == userContext.UserId));

        return sections;
    }
}
