using Application.Common.CQRS;
using Application.Common.Venues;
using Application.Database;
using Domain.Common;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Timetable.Timetable;

/// <summary>
/// Which venues are free on the given weekday(s) during [start, end)?
/// A venue is free only if it has no overlapping schedule slot on ANY of
/// the requested days (within the term when specified).
/// Weekly pattern only — date-specific reschedules are not considered.
/// No relationship scoping: directory-style search gated by permission only.
/// </summary>
/// <remarks>
/// "Overlapping" is not defined here: it comes from <see cref="VenueConflicts"/>, the same rule
/// the booking handlers enforce. A second copy of it would be free to drift from the one that
/// decides whether a slot may be saved.
/// </remarks>
public sealed class FreeVenues(IAppDbContext context)
    : IResultRequestHandler<FreeVenues.Query, List<FreeVenues.Row>>
{
    public sealed record Query(
        List<DayOfWeek>? Days,
        TimeOnly? Start,
        TimeOnly? End,
        Guid? TermId,
        VenueType? VenueType,
        int? MinCapacity
    ) : IResultRequest<List<Row>>;

    public sealed record Row
    {
        public required Guid Id { get; init; }
        public required string Name { get; init; }
        public required VenueType VenueType { get; init; }
        public required int Capacity { get; init; }
        public string? Building { get; init; }
        public string? Floor { get; init; }
    };

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Days)
                .NotNull()
                .WithMessage("يجب تحديد يوم واحد على الأقل.")
                .Must(d => d is { Count: > 0 })
                .WithMessage("يجب تحديد يوم واحد على الأقل.");
            RuleFor(x => x.Start).NotNull().WithMessage("يجب تحديد وقت البداية.");
            RuleFor(x => x.End).NotNull().WithMessage("يجب تحديد وقت النهاية.");
            RuleFor(x => x.End)
                .GreaterThan(x => x.Start)
                .When(x => x.Start.HasValue && x.End.HasValue)
                .WithMessage("وقت النهاية يجب أن يكون بعد وقت البداية.");
            RuleFor(x => x.MinCapacity).GreaterThanOrEqualTo(0).When(x => x.MinCapacity.HasValue);
        }
    }

    public async Task<Result<List<Row>>> Handle(Query query, CancellationToken ct = default)
    {
        var days = query.Days!;
        var start = query.Start!.Value;
        var end = query.End!.Value;

        var occupied = context.SectionScheduleSlots.Overlapping(days, start, end);

        if (query.TermId.HasValue)
            occupied = occupied.Where(s => s.Section.CourseOffering.TermId == query.TermId.Value);

        var occupiedVenueIds = occupied.Select(s => s.VenueId).Distinct();

        var free = context.Venues.Where(v => !occupiedVenueIds.Contains(v.Id));

        if (query.VenueType.HasValue)
            free = free.Where(v => v.VenueType == query.VenueType.Value);
        if (query.MinCapacity.HasValue)
            free = free.Where(v => v.Capacity >= query.MinCapacity.Value);

        return await free.OrderBy(v => v.Name)
            .Select(v => new Row
            {
                Id = v.Id,
                Name = v.Name,
                VenueType = v.VenueType,
                Capacity = v.Capacity,
                Building = v.Building,
                Floor = v.Floor,
            })
            .ToListAsync(ct);
    }
}
