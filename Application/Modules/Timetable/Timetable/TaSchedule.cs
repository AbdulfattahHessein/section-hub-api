using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Timetable.Timetable;

/// <summary>
/// Where is a given TA working? Weekly pattern from schedule slots joined
/// with section staff. When <see cref="Query.Date"/> is given, materialized
/// sessions on that date (effective TA, excluding cancelled) take precedence
/// over the weekly pattern for the affected sections.
/// No relationship scoping: directory-style search gated by permission only.
/// </summary>
public sealed class TaSchedule(IAppDbContext context)
    : IResultRequestHandler<TaSchedule.Query, List<TaSchedule.Row>>
{
    public sealed record Query(
        Guid TaId,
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
        public required Guid VenueId { get; init; }
        public required string VenueName { get; init; }
        public required DayOfWeek DayOfWeek { get; init; }
        public required TimeOnly StartTime { get; init; }
        public required TimeOnly EndTime { get; init; }
        public required bool IsPrimary { get; init; }
        public required bool IsActual { get; init; }
        public SessionStatus? SessionStatus { get; init; }
        public DateOnly? Date { get; init; }
    };

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.TaId).NotEmpty();
            RuleFor(x => x.DayOfWeek).IsInEnum().When(x => x.DayOfWeek.HasValue);
            RuleFor(x => x.End)
                .GreaterThan(x => x.Start)
                .When(x => x.Start.HasValue && x.End.HasValue)
                .WithMessage("وقت النهاية يجب أن يكون بعد وقت البداية.");
        }
    }

    public async Task<Result<List<Row>>> Handle(Query query, CancellationToken ct = default)
    {
        if (!await context.Users.AnyAsync(x => x.Id == query.TaId, ct))
            return User.Errors.NotFound(query.TaId);

        var day = query.Date?.DayOfWeek ?? query.DayOfWeek;

        HashSet<Guid> overridden = [];
        if (query.Date.HasValue)
        {
            overridden = (
                await context
                    .ActualSectionSessions.Where(s =>
                        s.Date == query.Date.Value
                        && s.Section.Staff.Any(st => st.TA_UserId == query.TaId)
                    )
                    .Select(s => s.SectionId)
                    .Distinct()
                    .ToListAsync(ct)
            ).ToHashSet();
        }

        var slots = context.SectionScheduleSlots.Where(s =>
            s.Section.Staff.Any(st => st.TA_UserId == query.TaId)
        );

        if (query.TermId.HasValue)
            slots = slots.Where(s => s.Section.CourseOffering.TermId == query.TermId.Value);
        if (day.HasValue)
            slots = slots.Where(s => s.DayOfWeek == day.Value);
        if (overridden.Count > 0)
            slots = slots.Where(s => !overridden.Contains(s.SectionId));

        var rows = await slots
            .ApplyTimeFilter(query.Time, query.Start, query.End)
            .Select(s => new Row
            {
                SectionId = s.SectionId,
                SectionNumber = s.Section.SectionNumber,
                CourseCode = s.Section.CourseOffering.Course.Code,
                CourseTitle = s.Section.CourseOffering.Course.Title,
                VenueId = s.VenueId,
                VenueName = s.Venue.Name,
                DayOfWeek = s.DayOfWeek,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                IsPrimary = s
                    .Section.Staff.Where(st => st.TA_UserId == query.TaId)
                    .Select(st => st.IsPrimary)
                    .FirstOrDefault(),
                IsActual = false,
            })
            .ToListAsync(ct);

        if (query.Date.HasValue)
        {
            var actuals = context.ActualSectionSessions.Where(s =>
                s.Date == query.Date.Value
                && s.EffectiveTA_Id == query.TaId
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
                        VenueId = s.VenueId,
                        VenueName = s.Venue.Name,
                        DayOfWeek = query.Date.Value.DayOfWeek,
                        StartTime = s.StartTime,
                        EndTime = s.EndTime,
                        IsPrimary = s
                            .Section.Staff.Where(st => st.TA_UserId == s.EffectiveTA_Id)
                            .Select(st => st.IsPrimary)
                            .FirstOrDefault(),
                        IsActual = true,
                        SessionStatus = s.Status,
                        Date = s.Date,
                    })
                    .ToListAsync(ct)
            );
        }

        return rows.OrderBy(r => r.DayOfWeek).ThenBy(r => r.StartTime).ToList();
    }
}
