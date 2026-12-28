using Application.Common.Venues;
using Application.Database;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Common.Sections;

/// <summary>
/// One way a slot collides with another one, already worded for the screen that shows it.
/// <see cref="Kind"/> is "venue", "ta" or "student" so the UI can group or tone them without
/// parsing Arabic.
/// </summary>
public sealed record SlotClash(string Kind, string Message);

/// <summary>
/// Finds what a slot would collide with: the room, a TA who is already teaching then, and the
/// students who would be in two places at once.
///
/// These are warnings, not refusals. The timetable already holds clashes that came in with the
/// seeded demo data, and a save that refuses them leaves the row nobody can edit: the owner has
/// to delete it and start again, and the clash stays until they do. Warning lets the fix happen
/// in one step and still tells the truth about what the row does to the timetable.
/// </summary>
public static class SlotClashes
{
    /// <summary>
    /// Everything the slot (section, room, day, start, end) would clash with, ignoring the slot
    /// being edited. Empty when it clashes with nothing.
    /// </summary>
    public static async Task<List<SlotClash>> FindSlotClashesAsync(
        this IAppDbContext context,
        Guid sectionId,
        Guid venueId,
        DayOfWeek day,
        TimeOnly start,
        TimeOnly end,
        Guid? excludeSlotId = null,
        CancellationToken ct = default
    )
    {
        var clashes = new List<SlotClash>();

        // Half-open intervals, the same definition the venue guard and the free-venue search use,
        // and the section's own other rows are not a clash with itself.
        var overlapping = context
            .SectionScheduleSlots.Overlapping(day, start, end)
            .Where(x => x.SectionId != sectionId);

        if (excludeSlotId is not null)
        {
            var exclude = excludeSlotId.Value;
            overlapping = overlapping.Where(x => x.Id != exclude);
        }

        // 1. The room.
        var venueName = await context
            .Venues.Where(x => x.Id == venueId)
            .Select(x => x.Name)
            .FirstOrDefaultAsync(ct);

        var venueHits = await overlapping
            .Where(x => x.VenueId == venueId)
            .Select(x => new
            {
                Code = x.Section.CourseOffering.Course.Code,
                x.Section.SectionNumber,
            })
            .Take(3)
            .ToListAsync(ct);

        if (venueHits.Count > 0)
        {
            var others = string.Join(
                "، ",
                venueHits.Select(h => $"{h.Code} {h.SectionNumber}")
            );
            clashes.Add(
                new SlotClash(
                    "venue",
                    $"القاعة «{venueName}» محجوزة في نفس الوقت لـ {others}."
                )
            );
        }

        // 2. A TA who already teaches then: the same person cannot be in two labs.
        var taIds = await context
            .SectionStaff.Where(x => x.SectionId == sectionId)
            .Select(x => x.TA_UserId)
            .ToListAsync(ct);

        if (taIds.Count > 0)
        {
            var taNames = await context
                .Users.Where(x => taIds.Contains(x.Id))
                .Select(x => x.Name)
                .ToListAsync(ct);

            var taHits = await overlapping
                .Where(x => x.Section.Staff.Any(s => taIds.Contains(s.TA_UserId)))
                .Select(x => new
                {
                    Code = x.Section.CourseOffering.Course.Code,
                    x.Section.SectionNumber,
                })
                .Take(3)
                .ToListAsync(ct);

            if (taHits.Count > 0)
            {
                var others = string.Join(
                    "، ",
                    taHits.Select(h => $"{h.Code} {h.SectionNumber}")
                );
                clashes.Add(
                    new SlotClash(
                        "ta",
                        $"المعيد {string.Join(" و", taNames)} عنده {others} في نفس الوقت."
                    )
                );
            }
        }

        // 3. The students: whoever sits in this section and is also enrolled in a section that
        //    meets then has a timetable that cannot be walked.
        var studentIds = await context
            .SectionEnrollments.Where(x => x.SectionId == sectionId)
            .Select(x => x.StudentId)
            .ToListAsync(ct);

        if (studentIds.Count > 0)
        {
            var studentHits = await overlapping
                .Where(x => x.Section.Enrollments.Any(e => studentIds.Contains(e.StudentId)))
                .Select(x => new
                {
                    Code = x.Section.CourseOffering.Course.Code,
                    x.Section.SectionNumber,
                    Count = x.Section.Enrollments.Count(e => studentIds.Contains(e.StudentId)),
                })
                .Take(3)
                .ToListAsync(ct);

            if (studentHits.Count > 0)
            {
                var others = string.Join(
                    "، ",
                    studentHits.Select(h => $"{h.Code} {h.SectionNumber} ({h.Count} طالب)")
                );
                clashes.Add(
                    new SlotClash(
                        "student",
                        $"طلاب من السكشن مسكنين كذلك في {others} في نفس الوقت."
                    )
                );
            }
        }

        return clashes;
    }
}
