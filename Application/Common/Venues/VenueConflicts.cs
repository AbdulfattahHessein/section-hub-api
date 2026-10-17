using Application.Database;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Common.Venues;

/// <summary>
/// Venue double-booking checks as IAppDbContext extensions. Intervals are
/// half-open [start, end) so meetings that merely touch (end == start) do not
/// collide, and Cancelled bookings never hold the venue.
/// </summary>
public static class VenueConflicts
{
    /// <summary>
    /// True when a non-cancelled session books the venue on the same date with
    /// an overlapping interval. Pass <paramref name="excludeSessionId"/> when
    /// re-booking an existing session so it does not conflict with itself.
    /// </summary>
    public static Task<bool> HasSessionConflictAsync(
        this IAppDbContext context,
        Guid venueId,
        DateOnly date,
        TimeOnly start,
        TimeOnly end,
        Guid? excludeSessionId = null,
        CancellationToken ct = default
    )
    {
        var query = context.ActualSectionSessions.Where(x =>
            x.VenueId == venueId
            && x.Date == date
            && x.StartTime < end
            && start < x.EndTime
            && x.Status != SessionStatus.Cancelled
        );

        if (excludeSessionId is not null)
            query = query.Where(x => x.Id != excludeSessionId.Value);

        return query.AnyAsync(ct);
    }

    /// <summary>
    /// True when another weekly slot books the venue on the same day with an
    /// overlapping interval. Pass <paramref name="excludeSlotId"/> for updates.
    /// </summary>
    public static Task<bool> HasSlotConflictAsync(
        this IAppDbContext context,
        Guid venueId,
        DayOfWeek day,
        TimeOnly start,
        TimeOnly end,
        Guid? excludeSlotId = null,
        CancellationToken ct = default
    )
    {
        var query = context.SectionScheduleSlots.Where(x =>
            x.VenueId == venueId && x.DayOfWeek == day && x.StartTime < end && start < x.EndTime
        );

        if (excludeSlotId is not null)
            query = query.Where(x => x.Id != excludeSlotId.Value);

        return query.AnyAsync(ct);
    }
}
