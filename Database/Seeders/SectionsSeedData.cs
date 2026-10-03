using Application.Database;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

/// <summary>
/// Demo sections for CS211 / Fall 2026: S1 + S2 with staff, weekly slots and
/// student enrollments. Idempotent: skips whatever already exists.
/// </summary>
internal static class SectionsSeedData
{
    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        var offering = await context.CourseOfferings
            .Include(x => x.Course)
            .Include(x => x.Term)
            .ThenInclude(x => x.AcademicYear)
            .SingleOrDefaultAsync(
                x => x.Course.Code == AcademicSeedData.CourseCode1
                    && x.Term.TermType == Domain.Modules.Academic.TermType.Fall
                    && x.Term.AcademicYear.Name == AcademicSeedData.YearName,
                cancellationToken
            );
        if (offering is null)
            return;

        var ta1 = await context.Users.SingleOrDefaultAsync(x => x.Email == "ta@sectionhub.local", cancellationToken);
        var ta2 = await context.Users.SingleOrDefaultAsync(x => x.Email == "ta2@sectionhub.local", cancellationToken);
        var lab1 = await context.Venues.SingleOrDefaultAsync(x => x.Name == "معمل حاسب 1", cancellationToken);
        var lab2 = await context.Venues.SingleOrDefaultAsync(x => x.Name == "معمل حاسب 2", cancellationToken);
        if (ta1 is null || ta2 is null || lab1 is null || lab2 is null)
            return;

        var students = await context.Users
            .Include(x => x.UserRoles)
            .ThenInclude(x => x.Role)
            .Where(x => x.IsActive
                && x.Email.StartsWith("student")
                && x.UserRoles.Any(r => r.Role.Name == Role.Names.Student))
            .OrderBy(x => x.Email)
            .ToListAsync(cancellationToken);

        var specs = new[]
        {
            new
            {
                Number = "S1",
                Primary = ta1,
                VenueId = lab1.Id,
                Day = DayOfWeek.Saturday,
                Start = new TimeOnly(10, 0),
                End = new TimeOnly(12, 0),
            },
            new
            {
                Number = "S2",
                Primary = ta2,
                VenueId = lab2.Id,
                Day = DayOfWeek.Monday,
                Start = new TimeOnly(10, 0),
                End = new TimeOnly(12, 0),
            },
        };

        var sections = new List<Section>();
        foreach (var spec in specs)
        {
            var section = await context.Sections.SingleOrDefaultAsync(
                x => x.CourseOfferingId == offering.Id && x.SectionNumber == spec.Number,
                cancellationToken
            );
            if (section is null)
            {
                section = new Section
                {
                    CourseOfferingId = offering.Id,
                    SectionNumber = spec.Number,
                    MaxCapacity = 30,
                };
                await context.Sections.AddAsync(section, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
            }

            sections.Add(section);

            var staffExists = await context.SectionStaff.AnyAsync(
                x => x.SectionId == section.Id && x.TA_UserId == spec.Primary.Id,
                cancellationToken
            );
            if (!staffExists)
            {
                await context.SectionStaff.AddAsync(
                    new SectionStaff
                    {
                        SectionId = section.Id,
                        TA_UserId = spec.Primary.Id,
                        IsPrimary = true,
                    },
                    cancellationToken
                );
            }

            var slotExists = await context.SectionScheduleSlots.AnyAsync(
                x => x.SectionId == section.Id && x.DayOfWeek == spec.Day,
                cancellationToken
            );
            if (!slotExists)
            {
                await context.SectionScheduleSlots.AddAsync(
                    new SectionScheduleSlot
                    {
                        SectionId = section.Id,
                        VenueId = spec.VenueId,
                        DayOfWeek = spec.Day,
                        StartTime = spec.Start,
                        EndTime = spec.End,
                    },
                    cancellationToken
                );
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        // Split students across S1/S2 (first half / second half).
        var half = (students.Count + 1) / 2;
        for (var i = 0; i < students.Count; i++)
        {
            var section = sections[i < half ? 0 : 1];
            var enrolled = await context.SectionEnrollments.AnyAsync(
                x => x.SectionId == section.Id && x.StudentId == students[i].Id,
                cancellationToken
            );
            if (!enrolled)
            {
                await context.SectionEnrollments.AddAsync(
                    new SectionEnrollment { SectionId = section.Id, StudentId = students[i].Id },
                    cancellationToken
                );
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
