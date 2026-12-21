using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// Signing a sheet off publishes its numbers, so it happens only on a complete sheet:
/// an enrolled student without a status is a hole, not an absence.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class AttendanceSignOffTests(SectionHubFactory factory)
{
    [Fact]
    public async Task A_sheet_with_an_unmarked_student_cannot_be_signed_off()
    {
        var scenario = await ScenarioFactory.CreateAsync(factory);
        var admin = await factory.LoginAsync();

        var first = await admin.PostAsJsonAsync(
            "/api/attendance/mark",
            new
            {
                sessionId = scenario.HomeSessionId,
                studentId = scenario.EnrolledStudentId,
                status = 1,
                excusedReason = (string?)null,
            }
        );
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // One of the two enrolled students is still unmarked.
        var incomplete = await admin.PostAsJsonAsync(
            $"/api/attendance/sessions/{scenario.HomeSessionId}/close",
            new { }
        );
        Assert.Equal(HttpStatusCode.UnprocessableEntity, incomplete.StatusCode);

        var second = await factory.DbAsync(db =>
            db
                .SectionEnrollments.Where(e =>
                    e.SectionId == scenario.HomeSectionId && e.StudentId != scenario.EnrolledStudentId
                )
                .Select(e => e.StudentId)
                .FirstAsync()
        );

        var last = await admin.PostAsJsonAsync(
            "/api/attendance/mark",
            new
            {
                sessionId = scenario.HomeSessionId,
                studentId = second,
                status = 2,
                excusedReason = (string?)null,
            }
        );
        Assert.Equal(HttpStatusCode.OK, last.StatusCode);

        var complete = await admin.PostAsJsonAsync(
            $"/api/attendance/sessions/{scenario.HomeSessionId}/close",
            new { }
        );
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
    }
}
