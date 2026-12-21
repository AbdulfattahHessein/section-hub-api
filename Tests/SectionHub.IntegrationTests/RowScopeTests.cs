using System.Net;
using System.Net.Http.Json;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// A permission says what a user may do, not on which rows. These pin the second half:
/// a TA reaches only the sections they teach, and a student only their own timetable.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class RowScopeTests(SectionHubFactory factory)
{
    private const string LeadEmail = "lead@sectionhub.local";
    private const string StudentEmail = "student@sectionhub.local";

    [Fact]
    public async Task A_TA_cannot_update_a_session_outside_their_sections()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);
        var ta = await factory.LoginAsync(SectionHubFactory.TAEmail);

        var response = await ta.PutAsJsonAsync(
            $"/api/sessions/{scenario.HomeSessionId}",
            new
            {
                id = scenario.HomeSessionId,
                venueId = scenario.VenueId,
                date = "2026-10-06",
                startTime = "08:00",
                endTime = "10:00",
                status = 1,
                changeReason = (string?)null,
            }
        );

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_TA_cannot_read_a_session_outside_their_sections()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);
        var ta = await factory.LoginAsync(SectionHubFactory.TAEmail);

        var response = await ta.GetAsync($"/api/sessions/{scenario.HomeSessionId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_TA_cannot_enroll_a_student_outside_their_sections()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);
        var ta = await factory.LoginAsync(SectionHubFactory.TAEmail);

        var response = await ta.PostAsJsonAsync(
            $"/api/sections/{scenario.HomeSectionId}/enrollments",
            new { sectionId = scenario.HomeSectionId, studentIds = new[] { scenario.OutsiderStudentId } }
        );

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_lead_cannot_write_curriculum_of_an_offering_they_do_not_lead()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);
        var lead = await factory.LoginAsync(LeadEmail);

        var response = await lead.PostAsJsonAsync(
            "/api/curriculum-weeks",
            new
            {
                courseOfferingId = scenario.OfferingId,
                weekNumber = 1,
                title = "Not mine",
                objectives = (string?)null,
            }
        );

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_student_reads_their_own_timetable_only()
    {
        var (me, other) = await factory.DbAsync(async db =>
        {
            var student = await db.Users.SingleAsync(x => x.Email == StudentEmail);
            var other = await db.Users.FirstAsync(x =>
                x.UserType == UserType.Student && x.Id != student.Id
            );
            return (student.Id, other.Id);
        });

        var client = await factory.LoginAsync(StudentEmail);

        var own = await client.GetAsync($"/api/timetable/student/{me}");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);

        var stranger = await client.GetAsync($"/api/timetable/student/{other}");
        Assert.Equal(HttpStatusCode.Forbidden, stranger.StatusCode);
    }
}
