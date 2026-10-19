using System.Linq.Expressions;
using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.ScheduleSlots;

public sealed class GetAll(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? SectionId, Guid? TermId) : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid SectionId { get; init; }
        public required string SectionNumber { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required Guid VenueId { get; init; }
        public required string VenueName { get; init; }
        public required string TaName { get; init; }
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
            CourseCode = s.Section.CourseOffering.Course.Code,
            CourseTitle = s.Section.CourseOffering.Course.Title,
            VenueId = s.VenueId,
            VenueName = s.Venue.Name,
            TaName =
                s.Section.Staff.Where(st => st.IsPrimary).Select(st => st.TA.Name).FirstOrDefault()
                ?? "",
            DayOfWeek = s.DayOfWeek,
            StartTime = s.StartTime,
            EndTime = s.EndTime,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .SectionScheduleSlots.ApplyFilters(query, context, userContext)
            .OrderBy(x => x.DayOfWeek)
            .ThenBy(x => x.StartTime)
            .Select(Selector)
            .ToListAsync(ct);
}

file static class Filter
{
    public static IQueryable<SectionScheduleSlot> ApplyFilters(
        this IQueryable<SectionScheduleSlot> slots,
        GetAll.Query q,
        IAppDbContext context,
        IUserContext userContext
    )
    {
        if (q.SectionId.HasValue)
            slots = slots.Where(x => x.SectionId == q.SectionId.Value);
        if (q.TermId.HasValue)
            slots = slots.Where(x => x.Section.CourseOffering.TermId == q.TermId.Value);

        // Relation-based scope: sections I belong to — no role names.
        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null)
            slots = slots.Where(x => scope.Contains(x.SectionId));

        return slots;
    }
}
