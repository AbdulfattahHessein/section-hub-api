using System.Net;
using System.Net.Http.Json;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// Rules that span a handler and the database: a section cannot shrink under its roster,
/// a week hosts one live session, and a grade belongs to a student of the offering.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class SectionAndGradingRulesTests(SectionHubFactory factory)
{
    [Fact]
    public async Task Capacity_cannot_drop_below_the_enrolled_students()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);
        var admin = await factory.LoginAsync();

        var shrink = await admin.PutAsJsonAsync(
            $"/api/sections/{scenario.HomeSectionId}",
            new { id = scenario.HomeSectionId, sectionNumber = "S1", maxCapacity = 1 }
        );
        Assert.Equal(HttpStatusCode.UnprocessableEntity, shrink.StatusCode);

        var restore = await admin.PutAsJsonAsync(
            $"/api/sections/{scenario.HomeSectionId}",
            new { id = scenario.HomeSectionId, sectionNumber = "S1", maxCapacity = 30 }
        );
        Assert.Equal(HttpStatusCode.NoContent, restore.StatusCode);
    }

    [Fact]
    public async Task A_makeup_shares_its_week_with_the_session_it_compensates()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);
        var admin = await factory.LoginAsync();

        // Compensating a live session is allowed: that session is the one being replaced.
        var allowed = await admin.PostAsJsonAsync(
            "/api/sessions/makeup",
            new
            {
                sectionId = scenario.HomeSectionId,
                weekNumber = 1,
                venueId = scenario.VenueId,
                date = "2026-10-20",
                startTime = "14:00",
                endTime = "16:00",
                changeReason = "integration test",
                makeupForSessionId = scenario.HomeSessionId,
            }
        );
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        // A second live session in the same week is refused.
        var blocked = await admin.PostAsJsonAsync(
            "/api/sessions/makeup",
            new
            {
                sectionId = scenario.HomeSectionId,
                weekNumber = 1,
                venueId = scenario.VenueId,
                date = "2026-10-21",
                startTime = "14:00",
                endTime = "16:00",
                changeReason = "integration test",
                makeupForSessionId = (Guid?)null,
            }
        );
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
    }

    [Fact]
    public async Task A_grade_needs_a_student_enrolled_in_the_offering()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);
        var admin = await factory.LoginAsync();

        var outsider = await admin.PutAsJsonAsync(
            "/api/gradebook/records",
            new
            {
                assessmentItemId = scenario.AssessmentItemId,
                studentId = scenario.OutsiderStudentId,
                sessionId = (Guid?)null,
                score = 5,
                notes = (string?)null,
            }
        );
        Assert.Equal(HttpStatusCode.UnprocessableEntity, outsider.StatusCode);

        var enrolled = await admin.PutAsJsonAsync(
            "/api/gradebook/records",
            new
            {
                assessmentItemId = scenario.AssessmentItemId,
                studentId = scenario.EnrolledStudentId,
                sessionId = (Guid?)null,
                score = 5,
                notes = (string?)null,
            }
        );
        Assert.Equal(HttpStatusCode.NoContent, enrolled.StatusCode);
    }
}
