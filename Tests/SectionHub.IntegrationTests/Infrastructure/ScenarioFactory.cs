using Domain.Modules.Academic;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;

namespace SectionHub.IntegrationTests.Infrastructure;

/// <summary>Ids of one throwaway course world, created once per test that needs it.</summary>
public sealed record Scenario(
    Guid OfferingId,
    Guid VenueId,
    Guid HomeSectionId,
    Guid HostSectionId,
    Guid HomeSessionId,
    Guid HostSessionId,
    Guid AssessmentItemId,
    Guid EnrolledStudentId,
    Guid OutsiderStudentId
);

/// <summary>
/// Builds the smallest coherent world a rule needs: one offering with two sections, one
/// week-1 session each, two enrolled students, one assessment item and one student who
/// belongs nowhere. Written straight through the context on purpose: a test about marking
/// should fail because marking is wrong, not because the setup went through the handlers.
/// </summary>
public static class ScenarioFactory
{
    public static Task<Scenario> CreateAsync(SectionHubFactory factory) =>
        factory.DbAsync(async db =>
        {
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var admin = await db.Users.SingleAsync(x => x.Email == SectionHubFactory.AdminEmail);
            var students = await db
                .Users.Where(x => x.IsActive && x.UserType == UserType.Student && x.Email.StartsWith("student"))
                .OrderBy(x => x.Email)
                .Take(3)
                .ToListAsync();
            var venue = await db.Venues.OrderBy(x => x.Name).FirstAsync();
            var start = new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero);
            var day = new DateOnly(2026, 10, 5);

            var year = new AcademicYear
            {
                Name = $"IT-{suffix}",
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
                Code = $"IT{suffix}",
                Title = $"Integration {suffix}",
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
            var home = new Section
            {
                CourseOffering = offering,
                SectionNumber = "S1",
                MaxCapacity = 30,
            };
            var host = new Section
            {
                CourseOffering = offering,
                SectionNumber = "S2",
                MaxCapacity = 30,
            };

            var homeSession = new ActualSectionSession
            {
                Section = home,
                WeekNumber = 1,
                Venue = venue,
                Date = day,
                StartTime = new TimeOnly(8, 0),
                EndTime = new TimeOnly(10, 0),
                OriginalTA = admin,
                EffectiveTA = admin,
                Status = SessionStatus.Scheduled,
            };
            var hostSession = new ActualSectionSession
            {
                Section = host,
                WeekNumber = 1,
                Venue = venue,
                Date = day,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(12, 0),
                OriginalTA = admin,
                EffectiveTA = admin,
                Status = SessionStatus.Scheduled,
            };
            var item = new AssessmentItem
            {
                CourseOffering = offering,
                Title = "Quiz",
                Category = AssessmentCategory.Quiz,
                MaxScore = 10,
            };

            db.AcademicYears.Add(year);
            db.Courses.Add(course);
            db.Sections.AddRange(home, host);
            db.ActualSectionSessions.AddRange(homeSession, hostSession);
            db.AssessmentItems.Add(item);
            db.SectionStaff.Add(new SectionStaff { Section = home, TA = admin, IsPrimary = true });
            db.SectionEnrollments.AddRange(
                new SectionEnrollment { Section = home, Student = students[0] },
                new SectionEnrollment { Section = home, Student = students[1] }
            );

            await db.SaveChangesAsync();

            return new Scenario(
                offering.Id,
                venue.Id,
                home.Id,
                host.Id,
                homeSession.Id,
                hostSession.Id,
                item.Id,
                students[0].Id,
                students[2].Id
            );
        });
}
