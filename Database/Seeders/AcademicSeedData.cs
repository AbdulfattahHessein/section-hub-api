using Application.Database;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

/// <summary>
/// Demo academic structure: year 2026/2027 (active), Fall 2026 (current) +
/// Spring 2027 terms, CS211/CS351 courses, Fall offerings.
/// Idempotent: skips whatever already exists (by natural keys).
/// </summary>
internal static class AcademicSeedData
{
    public const string YearName = "2026/2027";
    public const string CourseCode1 = "CS211";
    public const string CourseCode2 = "CS351";
    public const string LeadEmail = "lead@sectionhub.local";

    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        var year = await context.AcademicYears.SingleOrDefaultAsync(
            x => x.Name == YearName,
            cancellationToken
        );
        if (year is null)
        {
            year = new AcademicYear
            {
                Name = YearName,
                StartDate = new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero),
                EndDate = new DateTimeOffset(2027, 8, 31, 0, 0, 0, TimeSpan.Zero),
                IsActive = true,
                IsArchived = false,
            };
            await context.AcademicYears.AddAsync(year, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            // Only one active year: deactivate any other that was active.
            await context.AcademicYears
                .Where(x => x.IsActive && x.Id != year.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(y => y.IsActive, false), cancellationToken);
        }

        var fall = await context.Terms.SingleOrDefaultAsync(
            x => x.AcademicYearId == year.Id && x.TermType == TermType.Fall,
            cancellationToken
        );
        if (fall is null)
        {
            fall = new Term
            {
                AcademicYearId = year.Id,
                TermType = TermType.Fall,
                StartDate = new DateTimeOffset(2026, 9, 20, 0, 0, 0, TimeSpan.Zero),
                EndDate = new DateTimeOffset(2027, 1, 15, 0, 0, 0, TimeSpan.Zero),
                IsCurrent = true,
            };
            await context.Terms.AddAsync(fall, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            await context.Terms
                .Where(x => x.IsCurrent && x.Id != fall.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(t => t.IsCurrent, false), cancellationToken);
        }

        var spring = await context.Terms.SingleOrDefaultAsync(
            x => x.AcademicYearId == year.Id && x.TermType == TermType.Spring,
            cancellationToken
        );
        if (spring is null)
        {
            spring = new Term
            {
                AcademicYearId = year.Id,
                TermType = TermType.Spring,
                StartDate = new DateTimeOffset(2027, 2, 1, 0, 0, 0, TimeSpan.Zero),
                EndDate = new DateTimeOffset(2027, 6, 15, 0, 0, 0, TimeSpan.Zero),
                IsCurrent = false,
            };
            await context.Terms.AddAsync(spring, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        var course1 = await context.Courses.SingleOrDefaultAsync(
            x => x.Code == CourseCode1,
            cancellationToken
        );
        if (course1 is null)
        {
            course1 = new Course
            {
                Code = CourseCode1,
                Title = "Data Structures",
                Department = "CS",
                AcademicLevel = 2,
            };
            await context.Courses.AddAsync(course1, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        var course2 = await context.Courses.SingleOrDefaultAsync(
            x => x.Code == CourseCode2,
            cancellationToken
        );
        if (course2 is null)
        {
            course2 = new Course
            {
                Code = CourseCode2,
                Title = "Operating Systems",
                Department = "CS",
                AcademicLevel = 3,
            };
            await context.Courses.AddAsync(course2, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        var lead = await context.Users.SingleOrDefaultAsync(x => x.Email == LeadEmail, cancellationToken);
        if (lead is null)
            return; // Demo users seed runs before this; without a lead we cannot offer courses.

        foreach (var course in new[] { course1, course2 })
        {
            var exists = await context.CourseOfferings.AnyAsync(
                x => x.CourseId == course.Id && x.TermId == fall.Id,
                cancellationToken
            );
            if (exists)
                continue;

            await context.CourseOfferings.AddAsync(
                new CourseOffering
                {
                    CourseId = course.Id,
                    TermId = fall.Id,
                    LeadInstructorId = lead.Id,
                    YearWorkMaxScore = 20,
                },
                cancellationToken
            );
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
