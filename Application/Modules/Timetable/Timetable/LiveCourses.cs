using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Timetable.Timetable;

/// <summary>
/// Which courses are running? Weekly teaching pattern (slots × staff TAs).
/// When <see cref="Query.Date"/> is given, materialized sessions on that
/// date (excluding cancelled) take precedence over the weekly pattern for
/// the affected sections. With a point-in-time filter this answers
/// "what is running right now".
/// No relationship scoping: directory-style search gated by permission only.
/// </summary>
public sealed class LiveCourses(IAppDbContext context)
    : IResultRequestHandler<LiveCourses.Query, List<LiveCourses.Row>>
{
    public sealed record Query(
        Guid? TermId,
        DayOfWeek? DayOfWeek,
        TimeOnly? Time,
        TimeOnly? Start,
        TimeOnly? End,
        DateOnly? Date
    ) : IResultRequest<List<Row>>;

    public sealed record Row
    {
        public required Guid CourseId { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required Guid CourseOfferingId { get; init; }
        public required Guid SectionId { get; init; }
        public required string SectionNumber { get; init; }
        public required Guid VenueId { get; init; }
        public required string VenueName { get; init; }
        public required Guid TaId { get; init; }
        public required string TaName { get; init; }
        public required bool IsPrimary { get; init; }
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
            RuleFor(x => x.DayOfWeek).IsInEnum().When(x => x.DayOfWeek.HasValue);
            RuleFor(x => x.End)
                .GreaterThan(x => x.Start)
                .When(x => x.Start.HasValue && x.End.HasValue)
                .WithMessage("وقت النهاية يجب أن يكون بعد وقت البداية.");
        }
    }

    public async Task<Result<List<Row>>> Handle(Query query, CancellationToken ct = default)
    {
        var day = query.Date?.DayOfWeek ?? query.DayOfWeek;

        HashSet<Guid> overridden = [];
        if (query.Date.HasValue)
        {
            overridden = (
                await context
                    .ActualSectionSessions.Where(s => s.Date == query.Date.Value)
                    .Select(s => s.SectionId)
                    .Distinct()
                    .ToListAsync(ct)
            ).ToHashSet();
        }

        var slots = context.SectionScheduleSlots.AsQueryable();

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
                        CourseId = s.Section.CourseOffering.CourseId,
                        CourseCode = s.Section.CourseOffering.Course.Code,
                        CourseTitle = s.Section.CourseOffering.Course.Title,
                        CourseOfferingId = s.Section.CourseOfferingId,
                        SectionId = s.SectionId,
                        SectionNumber = s.Section.SectionNumber,
                        VenueId = s.VenueId,
                        VenueName = s.Venue.Name,
                        TaId = staff.TA_UserId,
                        TaName = staff.TA.Name,
                        IsPrimary = staff.IsPrimary,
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
                s.Date == query.Date.Value && s.Status != SessionStatus.Cancelled
            );

            if (query.TermId.HasValue)
                actuals = actuals.Where(s => s.Section.CourseOffering.TermId == query.TermId.Value);

            rows.AddRange(
                await actuals
                    .ApplyTimeFilter(query.Time, query.Start, query.End)
                    .Select(s => new Row
                    {
                        CourseId = s.Section.CourseOffering.CourseId,
                        CourseCode = s.Section.CourseOffering.Course.Code,
                        CourseTitle = s.Section.CourseOffering.Course.Title,
                        CourseOfferingId = s.Section.CourseOfferingId,
                        SectionId = s.SectionId,
                        SectionNumber = s.Section.SectionNumber,
                        VenueId = s.VenueId,
                        VenueName = s.Venue.Name,
                        TaId = s.EffectiveTA_Id,
                        TaName = s.EffectiveTA.Name,
                        IsPrimary = s
                            .Section.Staff.Where(st => st.TA_UserId == s.EffectiveTA_Id)
                            .Select(st => st.IsPrimary)
                            .FirstOrDefault(),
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

        return rows.OrderBy(r => r.CourseCode)
            .ThenBy(r => r.DayOfWeek)
            .ThenBy(r => r.StartTime)
            .ToList();
    }
}
