using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Application.Modules.Swaps.Matching;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// The exchange end to end: students ask, the matcher proposes, everyone confirms,
/// an administrator approves - and only then do the enrolments move, all of them.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class SwapFlowTests(SectionHubFactory factory)
{
    [Fact]
    public async Task A_direct_swap_moves_both_students_after_approval()
    {
        var scenario = await SwapScenarioFactory.CreateAsync(factory);

        await RequestAsync(scenario.StudentAEmail, scenario.SectionA, scenario.SectionB);
        await RequestAsync(scenario.StudentBEmail, scenario.SectionB, scenario.SectionA);

        await MatchAsync();

        var proposalId = await ProposalIdAsync(scenario.OfferingId);

        await ActAsync(scenario.StudentAEmail, $"api/swaps/proposals/{proposalId}/confirm");
        await ActAsync(scenario.StudentBEmail, $"api/swaps/proposals/{proposalId}/confirm");

        var admin = await factory.LoginAsync();
        var approved = await admin.PostAsJsonAsync(
            $"/api/swaps/proposals/{proposalId}/approve",
            new { }
        );
        Assert.Equal(HttpStatusCode.NoContent, approved.StatusCode);

        await factory.DbAsync(async db =>
        {
            Assert.True(
                await db.SectionEnrollments.AnyAsync(e =>
                    e.SectionId == scenario.SectionB && e.StudentId == scenario.StudentAId
                )
            );
            Assert.True(
                await db.SectionEnrollments.AnyAsync(e =>
                    e.SectionId == scenario.SectionA && e.StudentId == scenario.StudentBId
                )
            );
            Assert.Equal(
                SwapProposalStatus.Executed,
                await db
                    .SwapProposals.Where(p => p.Id == proposalId)
                    .Select(p => p.Status)
                    .SingleAsync()
            );
            Assert.All(
                await db.SwapRequests.Where(r => r.ProposalId == proposalId).ToListAsync(),
                r => Assert.Equal(SwapRequestStatus.Fulfilled, r.Status)
            );
            return 0;
        });
    }

    [Fact]
    public async Task A_student_rejection_cancels_the_proposal_and_releases_the_others()
    {
        var scenario = await SwapScenarioFactory.CreateAsync(factory);

        await RequestAsync(scenario.StudentAEmail, scenario.SectionA, scenario.SectionB);
        await RequestAsync(scenario.StudentBEmail, scenario.SectionB, scenario.SectionA);

        await MatchAsync();
        var proposalId = await ProposalIdAsync(scenario.OfferingId);

        await ActAsync(scenario.StudentBEmail, $"api/swaps/proposals/{proposalId}/reject");

        await factory.DbAsync(async db =>
        {
            Assert.Equal(
                SwapProposalStatus.Cancelled,
                await db.SwapProposals.Where(p => p.Id == proposalId).Select(p => p.Status).SingleAsync()
            );
            Assert.Equal(
                SwapRequestStatus.Pending,
                await db
                    .SwapRequests.Where(r =>
                        r.StudentId == scenario.StudentAId
                        && r.CourseOfferingId == scenario.OfferingId
                    )
                    .Select(r => r.Status)
                    .SingleAsync()
            );
            Assert.Equal(
                SwapRequestStatus.Rejected,
                await db
                    .SwapRequests.Where(r =>
                        r.StudentId == scenario.StudentBId
                        && r.CourseOfferingId == scenario.OfferingId
                    )
                    .Select(r => r.Status)
                    .SingleAsync()
            );
            // Nothing moved.
            Assert.True(
                await db.SectionEnrollments.AnyAsync(e =>
                    e.SectionId == scenario.SectionA && e.StudentId == scenario.StudentAId
                )
            );
            return 0;
        });
    }

    [Fact]
    public async Task Approval_refuses_when_an_enrolment_moved_and_changes_nothing()
    {
        var scenario = await SwapScenarioFactory.CreateAsync(factory);

        await RequestAsync(scenario.StudentAEmail, scenario.SectionA, scenario.SectionB);
        await RequestAsync(scenario.StudentBEmail, scenario.SectionB, scenario.SectionA);

        await MatchAsync();
        var proposalId = await ProposalIdAsync(scenario.OfferingId);

        await ActAsync(scenario.StudentAEmail, $"api/swaps/proposals/{proposalId}/confirm");
        await ActAsync(scenario.StudentBEmail, $"api/swaps/proposals/{proposalId}/confirm");

        // Someone unenrolled B after the proposal was built.
        await factory.DbAsync(async db =>
        {
            var row = await db.SectionEnrollments.SingleAsync(e =>
                e.SectionId == scenario.SectionB && e.StudentId == scenario.StudentBId
            );
            db.SectionEnrollments.Remove(row);
            await db.SaveChangesAsync();
            return 0;
        });

        var admin = await factory.LoginAsync();
        var approved = await admin.PostAsJsonAsync(
            $"/api/swaps/proposals/{proposalId}/approve",
            new { }
        );
        Assert.Equal(HttpStatusCode.UnprocessableEntity, approved.StatusCode);

        await factory.DbAsync(async db =>
        {
            // The other participant did not move either.
            Assert.True(
                await db.SectionEnrollments.AnyAsync(e =>
                    e.SectionId == scenario.SectionA && e.StudentId == scenario.StudentAId
                )
            );
            Assert.Equal(
                SwapProposalStatus.AwaitingAdmin,
                await db.SwapProposals.Where(p => p.Id == proposalId).Select(p => p.Status).SingleAsync()
            );
            return 0;
        });
    }

    [Fact]
    public async Task A_student_sees_their_position_in_the_offering_queue()
    {
        var scenario = await SwapScenarioFactory.CreateAsync(factory);

        await RequestAsync(scenario.StudentAEmail, scenario.SectionA, scenario.SectionB);
        await RequestAsync(scenario.StudentBEmail, scenario.SectionB, scenario.SectionA);

        // The second request is newer, so it waits behind the first: FIFO.
        var client = await factory.LoginAsync(scenario.StudentBEmail);
        var response = await client.GetAsync("/api/swaps/requests/mine");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var row = json.RootElement.GetProperty("data")[0];

        Assert.Equal(2, row.GetProperty("priorityRank").GetInt32());
        Assert.Equal(2, row.GetProperty("priorityTotal").GetInt32());
    }

    private async Task RequestAsync(string email, Guid from, Guid to)
    {
        var client = await factory.LoginAsync(email);
        var response = await client.PostAsJsonAsync(
            "/api/swaps/requests",
            new { fromSectionId = from, toSectionId = to }
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task ActAsync(string email, string path)
    {
        var client = await factory.LoginAsync(email);
        var response = await client.PostAsJsonAsync(path, new { });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>Runs the matcher directly instead of waiting for the hosted worker.</summary>
    private async Task MatchAsync()
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SwapCycleRunner>().MatchAsync();
    }

    private Task<Guid> ProposalIdAsync(Guid offeringId) =>
        factory.DbAsync(db =>
            db
                .SwapProposals.Where(p => p.CourseOfferingId == offeringId)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => p.Id)
                .FirstAsync()
        );
}
