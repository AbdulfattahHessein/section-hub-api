using Domain.Modules.Academic;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace SectionHub.IntegrationTests.Infrastructure;

/// <summary>One offering with three sections, one seeded student in each.</summary>
public sealed record SwapScenario(
    Guid OfferingId,
    Guid SectionA,
    Guid SectionB,
    Guid SectionC,
    Guid StudentAId,
    Guid StudentBId,
    Guid StudentCId,
    string StudentAEmail,
    string StudentBEmail,
    string StudentCEmail
);

public static class SwapScenarioFactory
{
    public static Task<SwapScenario> CreateAsync(SectionHubFactory factory) =>
        factory.DbAsync(async db =>
        {
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var admin = await db.Users.SingleAsync(x => x.Email == SectionHubFactory.AdminEmail);
            var students = await db
                .Users.Where(x => x.IsActive && x.UserType == UserType.Student && x.Email.StartsWith("student"))
                .OrderBy(x => x.Email)
                .Take(3)
                .ToListAsync();
            var start = new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero);

            var year = new AcademicYear
            {
                Name = $"SW-{suffix}",
                StartDate = start,
                EndDate = start.AddYears(1),
            };
            var term = new Term
            {
                AcademicYear = year,
                TermType = TermType.Fall,
                StartDate = start,
                EndDate = start.AddMonths(5),
            };
            var course = new Course
            {
                Code = $"SW{suffix}",
                Title = $"Swap {suffix}",
                Department = "Testing",
                AcademicLevel = 1,
            };
            var offering = new CourseOffering
            {
                Course = course,
                Term = term,
                LeadInstructor = admin,
                YearWorkMaxScore = 20,
            };

            var a = new Section
            {
                CourseOffering = offering,
                SectionNumber = "S1",
                MaxCapacity = 30,
            };
            var b = new Section
            {
                CourseOffering = offering,
                SectionNumber = "S2",
                MaxCapacity = 30,
            };
            var c = new Section
            {
                CourseOffering = offering,
                SectionNumber = "S3",
                MaxCapacity = 30,
            };

            db.AcademicYears.Add(year);
            db.Courses.Add(course);
            db.Sections.AddRange(a, b, c);
            db.SectionEnrollments.AddRange(
                new SectionEnrollment { Section = a, Student = students[0] },
                new SectionEnrollment { Section = b, Student = students[1] },
                new SectionEnrollment { Section = c, Student = students[2] }
            );

            await db.SaveChangesAsync();

            return new SwapScenario(
                offering.Id,
                a.Id,
                b.Id,
                c.Id,
                students[0].Id,
                students[1].Id,
                students[2].Id,
                students[0].Email,
                students[1].Email,
                students[2].Email
            );
        });
}
