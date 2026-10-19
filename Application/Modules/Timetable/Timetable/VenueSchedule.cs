using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Timetable.Timetable;

/// <summary>
/// Who is working in a given venue? One row per (slot × staff TA) from the
/// weekly pattern. When <see cref="Query.Date"/> is given, materialized
/// sessions on that date (excluding cancelled) take precedence over the
/// weekly pattern for the affected sections.
/// No relationship scoping: directory-style search gated by permission only.
/// </summary>
public sealed class VenueSchedule(IAppDbContext context)
    : IResultRequestHandler<VenueSchedule.Query, List<VenueSchedule.Row>>
{
    public sealed record Query(
        Guid VenueId,
        Guid? TermId,
        DayOfWeek? DayOfWeek,
        TimeOnly? Time,
        TimeOnly? Start,
        TimeOnly? End,
        DateOnly? Date
    ) : IResultRequest<List<Row>>;

    public sealed record Row
    {
        public required Guid SectionId { get; init; }
        public required string SectionNumber { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required Guid TaId { get; init; }
        public required string TaName { get; init; }
        public required bool IsPrimary { get; init; }
        public required Guid VenueId { get; init; }
        public required string VenueName { get; init; }
        public required DayOfWeek DayOfWeek { get; init; }
        public required TimeOnly StartTime { get; init; }
        public required TimeOnly EndTime { get; init; }
        public required bool IsActual { get; init; }
        public SessionStatus? SessionStatus { get; init; }
        public DateOnly? Date { get; init; }
    };

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.VenueId).NotEmpty();
            RuleFor(x => x.DayOfWeek).IsInEnum().When(x => x.DayOfWeek.HasValue);
            RuleFor(x => x.End)
                .GreaterThan(x => x.Start)
                .When(x => x.Start.HasValue && x.End.HasValue)
                .WithMessage("وقت النهاية يجب أن يكون بعد وقت البداية.");
        }
    }

    public async Task<Result<List<Row>>> Handle(Query query, CancellationToken ct = default)
    {
        var venue = await context
            .Venues.Where(x => x.Id == query.VenueId)
            .Select(x => new { x.Id, x.Name })
            .SingleOrDefaultAsync(ct);
        if (venue is null)
            return Venue.Errors.NotFound(query.VenueId);

        var day = query.Date?.DayOfWeek ?? query.DayOfWeek;

        HashSet<Guid> overridden = [];
        if (query.Date.HasValue)
        {
            var sectionsAtVenue = context
                .SectionScheduleSlots.Where(s => s.VenueId == query.VenueId)
                .Select(s => s.SectionId)
                .Distinct();

            overridden = (
                await context
                    .ActualSectionSessions.Where(s =>
                        s.Date == query.Date.Value && sectionsAtVenue.Contains(s.SectionId)
                    )
                    .Select(s => s.SectionId)
                    .Distinct()
                    .ToListAsync(ct)
            ).ToHashSet();
        }

        var slots = context.SectionScheduleSlots.Where(s => s.VenueId == query.VenueId);

        if (query.TermId.HasValue)
            slots = slots.Where(s => s.Section.CourseOffering.TermId == query.TermId.Value);
        if (day.HasValue)
            slots = slots.Where(s => s.DayOfWeek == day.Value);
        if (overridden.Count > 0)
            slots = slots.Where(s => !overridden.Contains(s.SectionId));

        var rows = await slots
            .ApplyTimeFilter(query.Time, query.Start, query.End)
            .SelectMany(
                s => s.Section.Staff,
                (s, staff) =>
                    new Row
                    {
                        SectionId = s.SectionId,
                        SectionNumber = s.Section.SectionNumber,
                        CourseCode = s.Section.CourseOffering.Course.Code,
                        CourseTitle = s.Section.CourseOffering.Course.Title,
                        TaId = staff.TA_UserId,
                        TaName = staff.TA.Name,
                        IsPrimary = staff.IsPrimary,
                        VenueId = s.VenueId,
                        VenueName = s.Venue.Name,
                        DayOfWeek = s.DayOfWeek,
                        StartTime = s.StartTime,
                        EndTime = s.EndTime,
                        IsActual = false,
                    }
            )
            .ToListAsync(ct);

        if (query.Date.HasValue)
        {
            var actuals = context.ActualSectionSessions.Where(s =>
                s.Date == query.Date.Value
                && s.VenueId == query.VenueId
                && s.Status != SessionStatus.Cancelled
            );

            if (query.TermId.HasValue)
                actuals = actuals.Where(s => s.Section.CourseOffering.TermId == query.TermId.Value);

            rows.AddRange(
                await actuals
                    .ApplyTimeFilter(query.Time, query.Start, query.End)
                    .Select(s => new Row
                    {
                        SectionId = s.SectionId,
                        SectionNumber = s.Section.SectionNumber,
                        CourseCode = s.Section.CourseOffering.Course.Code,
                        CourseTitle = s.Section.CourseOffering.Course.Title,
                        TaId = s.EffectiveTA_Id,
                        TaName = s.EffectiveTA.Name,
                        IsPrimary = s
                            .Section.Staff.Where(st => st.TA_UserId == s.EffectiveTA_Id)
                            .Select(st => st.IsPrimary)
                            .FirstOrDefault(),
                        VenueId = s.VenueId,
                        VenueName = s.Venue.Name,
                        DayOfWeek = query.Date.Value.DayOfWeek,
                        StartTime = s.StartTime,
                        EndTime = s.EndTime,
                        IsActual = true,
                        SessionStatus = s.Status,
                        Date = s.Date,
                    })
                    .ToListAsync(ct)
            );
        }

        return rows.OrderBy(r => r.DayOfWeek)
            .ThenBy(r => r.StartTime)
            .ThenBy(r => r.TaName)
            .ToList();
    }
}
