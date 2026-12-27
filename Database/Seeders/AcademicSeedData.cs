using Application.Database;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

/// <summary>
/// Demo academic structure: year 2026/2027 (active), Fall 2026 (current) +
/// Spring 2027 terms, 6 CS courses with Fall offerings spread over 3 leads.
/// Idempotent: skips whatever already exists (by natural keys).
/// </summary>
internal static class AcademicSeedData
{
    public const string YearName = "2026/2027";
    public const string CourseCode1 = "CS211";
    public const string CourseCode2 = "CS351";
    public const string LeadEmail = "lead@sectionhub.local";

    private static readonly (
        string Code,
        string Title,
        string Department,
        int Level,
        string LeadEmail
    )[] Courses =
    [
        ("CS101", "Introduction to Computing", "CS", 1, "lead2@sectionhub.local"),
        (CourseCode1, "Data Structures", "CS", 2, LeadEmail),
        ("CS251", "Databases", "CS", 2, "lead3@sectionhub.local"),
        ("CS301", "Algorithms", "CS", 3, LeadEmail),
        (CourseCode2, "Operating Systems", "CS", 3, "lead2@sectionhub.local"),
        ("CS401", "Computer Networks", "CS", 4, "lead3@sectionhub.local"),
    ];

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
            await context
                .AcademicYears.Where(x => x.IsActive && x.Id != year.Id)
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
                // The week runs Saturday to Friday: 19 Sep 2026 to 18 Dec 2026 is exactly
                // thirteen weeks. The dates stay editable in the admin UI, and the week count is
                // always derived from them, never stored.
                StartDate = new DateTimeOffset(2026, 9, 19, 0, 0, 0, TimeSpan.Zero),
                EndDate = new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero),
                IsCurrent = true,
            };
            await context.Terms.AddAsync(fall, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            // One current term per year, not one for the whole system.
            await context
                .Terms.Where(x =>
                    x.IsCurrent && x.Id != fall.Id && x.AcademicYearId == fall.AcademicYearId
                )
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
                // Saturday 6 Feb 2027 to Friday 2 Jul 2027: exactly twenty-one weeks.
                StartDate = new DateTimeOffset(2027, 2, 6, 0, 0, 0, TimeSpan.Zero),
                EndDate = new DateTimeOffset(2027, 7, 2, 0, 0, 0, TimeSpan.Zero),
                IsCurrent = false,
            };
            await context.Terms.AddAsync(spring, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        foreach (var (code, title, department, level, leadEmail) in Courses)
        {
            var course = await context.Courses.SingleOrDefaultAsync(
                x => x.Code == code,
                cancellationToken
            );
            if (course is null)
            {
                course = new Course
                {
                    Code = code,
                    Title = title,
                    Department = department,
                    AcademicLevel = level,
                };
                await context.Courses.AddAsync(course, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
            }

            var lead = await context.Users.SingleOrDefaultAsync(
                x => x.Email == leadEmail,
                cancellationToken
            );
            if (lead is null)
                continue; // Demo users seed runs before this; skip offering without its lead.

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
