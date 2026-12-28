using Application.Database;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

/// <summary>
/// Demo sections for every Fall 2026 offering: 3 sections each (S1..S3) with
/// rotating TAs, labs and slots, and all enrollable students split across them.
/// Idempotent: skips whatever already exists.
/// </summary>
internal static class SectionsSeedData
{
    private static readonly string[] TaEmails =
    [
        "ta@sectionhub.local",
        "ta2@sectionhub.local",
        "ta3@sectionhub.local",
        "ta4@sectionhub.local",
        "ta5@sectionhub.local",
    ];

    private static readonly string[] LabNames =
    [
        "معمل حاسب 1",
        "معمل حاسب 2",
        "معمل حاسب 3",
        "معمل حاسب 4",
    ];

    private static readonly (DayOfWeek Day, TimeOnly Start, TimeOnly End)[] Slots =
    [
        (DayOfWeek.Saturday, new TimeOnly(10, 0), new TimeOnly(12, 0)),
        (DayOfWeek.Sunday, new TimeOnly(12, 0), new TimeOnly(14, 0)),
        (DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(12, 0)),
        (DayOfWeek.Tuesday, new TimeOnly(14, 0), new TimeOnly(16, 0)),
        (DayOfWeek.Wednesday, new TimeOnly(10, 0), new TimeOnly(12, 0)),
        (DayOfWeek.Thursday, new TimeOnly(12, 0), new TimeOnly(14, 0)),
    ];

    private const int SectionsPerOffering = 3;

    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        var offerings = await context
            .CourseOfferings.Include(x => x.Course)
            .Include(x => x.Term)
                .ThenInclude(x => x.AcademicYear)
            .Where(x =>
                x.Term.TermType == Domain.Modules.Academic.TermType.Fall
                && x.Term.AcademicYear.Name == AcademicSeedData.YearName
            )
            .OrderBy(x => x.Course.Code)
            .ToListAsync(cancellationToken);
        if (offerings.Count == 0)
            return;

        // Ordered, not whatever the database returns: the section index picks the TA, so an
        // unordered list handed the same section to a different TA on every re-seed.
        var tas = await context
            .Users.Where(x => TaEmails.Contains(x.Email))
            .OrderBy(x => x.Email)
            .ToListAsync(cancellationToken);
        var labs = await context
            .Venues.Where(x => LabNames.Contains(x.Name))
            .ToListAsync(cancellationToken);
        if (tas.Count == 0 || labs.Count == 0)
            return;

        var students = await context
            .Users.Include(x => x.UserRoles)
                .ThenInclude(x => x.Role)
            .Where(x =>
                x.IsActive && x.Email.StartsWith("student") && x.UserType == UserType.Student
            )
            .OrderBy(x => x.Email)
            .ToListAsync(cancellationToken);

        var sectionIndex = 0;
        var offeringIndex = 0;
        foreach (var offering in offerings)
        {
            for (var n = 1; n <= SectionsPerOffering; n++)
            {
                var number = $"S{n}";
                var section = await context.Sections.SingleOrDefaultAsync(
                    x => x.CourseOfferingId == offering.Id && x.SectionNumber == number,
                    cancellationToken
                );
                if (section is null)
                {
                    section = new Section
                    {
                        CourseOfferingId = offering.Id,
                        SectionNumber = number,
                        MaxCapacity = 30,
                    };
                    await context.Sections.AddAsync(section, cancellationToken);
                    await context.SaveChangesAsync(cancellationToken);
                }

                var ta = tas[sectionIndex % tas.Count];
                var staffExists = await context.SectionStaff.AnyAsync(
                    x => x.SectionId == section.Id && x.TA_UserId == ta.Id,
                    cancellationToken
                );
                if (!staffExists)
                {
                    await context.SectionStaff.AddAsync(
                        new SectionStaff
                        {
                            SectionId = section.Id,
                            TA_UserId = ta.Id,
                            IsPrimary = true,
                        },
                        cancellationToken
                    );
                }

                // A student is enrolled in the same section number of every offering (the split
                // below is round-robin over one ordered list), so the slot has to depend on the
                // offering as well: with sectionIndex alone, three of a student's six sections
                // landed on Monday 10:00 and three on Thursday 12:00.
                var slot = Slots[(offeringIndex + n - 1) % Slots.Length];
                // Same idea for the room: two sections can only share a slot when they carry
                // different numbers (one section per number per offering), so the number picks
                // the lab and the three courses in one slot end up in three labs.
                var lab = labs[(n - 1) % labs.Count];
                // Any slot at all, not one on this weekday: a section's meeting gets moved by
                // hand (a clash fix, a room change), and re-adding the seeded one on the next
                // start would put the very clash back that someone just cleared.
                var slotExists = await context.SectionScheduleSlots.AnyAsync(
                    x => x.SectionId == section.Id,
                    cancellationToken
                );
                if (!slotExists)
                {
                    await context.SectionScheduleSlots.AddAsync(
                        new SectionScheduleSlot
                        {
                            SectionId = section.Id,
                            VenueId = lab.Id,
                            DayOfWeek = slot.Day,
                            StartTime = slot.Start,
                            EndTime = slot.End,
                        },
                        cancellationToken
                    );
                }

                sectionIndex++;
            }

            offeringIndex++;
            await context.SaveChangesAsync(cancellationToken);

            // Split all students across this offering's sections (round-robin).
            var offeringSections = await context
                .Sections.Where(x => x.CourseOfferingId == offering.Id)
                .OrderBy(x => x.SectionNumber)
                .ToListAsync(cancellationToken);
            for (var i = 0; i < students.Count; i++)
            {
                var section = offeringSections[i % offeringSections.Count];
                var enrolled = await context.SectionEnrollments.AnyAsync(
                    x => x.SectionId == section.Id && x.StudentId == students[i].Id,
                    cancellationToken
                );
                if (!enrolled)
                {
                    await context.SectionEnrollments.AddAsync(
                        new SectionEnrollment
                        {
                            SectionId = section.Id,
                            StudentId = students[i].Id,
                        },
                        cancellationToken
                    );
                }
            }

            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
