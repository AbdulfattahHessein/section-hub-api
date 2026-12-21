using System.Net;
using System.Net.Http.Json;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// One row per student per course week, from both sides. The rule exists so a guest
/// attendance cannot coexist with an absence at home, and so a week never counts twice.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class AttendanceWeekTests(SectionHubFactory factory)
{
    private const int Present = 1;

    [Fact]
    public async Task A_guest_mark_blocks_the_home_section_for_the_same_week()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);
        var admin = await factory.LoginAsync();

        var guest = await admin.PostAsJsonAsync(
            "/api/attendance/mark",
            new
            {
                sessionId = scenario.HostSessionId,
                studentId = scenario.EnrolledStudentId,
                status = Present,
                excusedReason = (string?)null,
            }
        );
        Assert.Equal(HttpStatusCode.OK, guest.StatusCode);

        // The same student, the same week, in their own section: refused.
        var home = await admin.PostAsJsonAsync(
            "/api/attendance/mark",
            new
            {
                sessionId = scenario.HomeSessionId,
                studentId = scenario.EnrolledStudentId,
                status = Present,
                excusedReason = (string?)null,
            }
        );
        Assert.Equal(HttpStatusCode.UnprocessableEntity, home.StatusCode);

        // Re-marking the session that already holds the row stays quiet.
        var again = await admin.PostAsJsonAsync(
            "/api/attendance/mark",
            new
            {
                sessionId = scenario.HostSessionId,
                studentId = scenario.EnrolledStudentId,
                status = Present,
                excusedReason = (string?)null,
            }
        );
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task The_sheet_refuses_a_week_marked_elsewhere()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);
        var admin = await factory.LoginAsync();

        var guest = await admin.PostAsJsonAsync(
            "/api/attendance/mark",
            new
            {
                sessionId = scenario.HostSessionId,
                studentId = scenario.EnrolledStudentId,
                status = Present,
                excusedReason = (string?)null,
            }
        );
        Assert.Equal(HttpStatusCode.OK, guest.StatusCode);

        var sheet = await admin.PostAsJsonAsync(
            $"/api/attendance/sessions/{scenario.HomeSessionId}/marks",
            new
            {
                marks = new[]
                {
                    new
                    {
                        studentId = scenario.EnrolledStudentId,
                        status = Present,
                        excusedReason = (string?)null,
                    },
                },
            }
        );

        Assert.Equal(HttpStatusCode.UnprocessableEntity, sheet.StatusCode);
    }
}
