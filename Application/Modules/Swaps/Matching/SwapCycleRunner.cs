using Application.Database;
using Application.Modules.Swaps.Common;
using Application.Services.Notifications;
using Domain.Modules.Identity;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Matching;

/// <summary>
/// The periodic brain: expires what lapsed and proposes swap cycles for what did not.
/// It runs outside the request pipeline (a hosted worker), so a slow match never
/// blocks a student.
/// </summary>
/// <remarks>
/// Matching is idempotent by construction: a request leaves Pending only when it is
/// claimed into a proposal, and the claim is a conditional UPDATE inside the same
/// transaction as the proposal insert. Two runs cannot both claim the same request,
/// and a failed one rolls its claims back.
/// </remarks>
public sealed class SwapCycleRunner(
    IAppDbContext context,
    SwapSettings settings,
    INotificationDispatcher notifications
)
{
    public async Task RunAsync(CancellationToken ct = default)
    {
        await ExpireAsync(ct);
        await MatchAsync(ct);
    }

    /// <summary>Closes lapsed proposals and requests, releasing what they held.</summary>
    public async Task<int> ExpireAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;

        var proposals = await context
            .SwapProposals.Include(p => p.Requests)
            .Include(p => p.Participants)
            .Include(p => p.CourseOffering)
                .ThenInclude(o => o.Course)
            .Where(p =>
                (p.Status == SwapProposalStatus.AwaitingStudents
                    || p.Status == SwapProposalStatus.AwaitingAdmin)
                && p.ExpiresAt < now
            )
            .ToListAsync(ct);

        foreach (var proposal in proposals)
        {
            proposal.Status = SwapProposalStatus.Expired;

            foreach (var request in proposal.Requests)
            {
                request.Status = SwapRequestStatus.Pending;
                request.ProposalId = null;
            }

            await SwapNotifications.ProposalCancelledAsync(
                notifications,
                proposal.Participants.Select(p => p.StudentId).ToList(),
                proposal.CourseOffering.Course.Code,
                proposal.Id,
                ct
            );
        }

        var lapsedRequests = await context
            .SwapRequests.Where(r => r.Status == SwapRequestStatus.Pending && r.ExpiresAt < now)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, SwapRequestStatus.Expired), ct);

        await context.SaveChangesAsync(ct);

        return proposals.Count + lapsedRequests;
    }

    /// <summary>Finds rings among pending requests and turns each into a proposal.</summary>
    public async Task<int> MatchAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;

        var requests = await context
            .SwapRequests.Where(r =>
                r.Status == SwapRequestStatus.Pending
                && r.ProposalId == null
                && r.ExpiresAt > now
            )
            .OrderBy(r => r.CreatedAt)
            .Select(r => new
            {
                r.Id,
                r.StudentId,
                r.FromSectionId,
                r.ToSectionId,
                r.CourseOfferingId,
                r.CreatedAt,
            })
            .ToListAsync(ct);

        var created = 0;

        foreach (var offering in requests.GroupBy(r => r.CourseOfferingId))
        {
            var edges = offering
                .Select(r => new SwapEdge(
                    r.Id,
                    r.StudentId,
                    r.FromSectionId,
                    r.ToSectionId,
                    r.CreatedAt
                ))
                .ToList();

            var cycles = SwapCycleFinder.Find(edges, settings.MaxCycleLength);
            if (cycles.Count == 0)
                continue;

            var offeringLabel = await context
                .CourseOfferings.Where(o => o.Id == offering.Key)
                .Select(o => o.Course.Code)
                .SingleAsync(ct);

            foreach (var cycle in cycles)
            {
                var proposal = new SwapProposal
                {
                    CourseOfferingId = offering.Key,
                    Status = SwapProposalStatus.AwaitingStudents,
                    ExpiresAt = now.AddHours(settings.StudentConfirmHours),
                };

                foreach (var edge in cycle)
                {
                    proposal.Participants.Add(
                        new SwapProposalParticipant
                        {
                            StudentId = edge.StudentId,
                            FromSectionId = edge.FromSectionId,
                            ToSectionId = edge.ToSectionId,
                            Response = SwapParticipantResponse.Pending,
                        }
                    );
                }

                var requestIds = cycle.Select(e => e.RequestId).ToList();

                await using var transaction = await context.Database.BeginTransactionAsync(ct);

                // The proposal row has to exist before the requests point at it (the FK),
                // and the whole claim is one transaction: a lost race rolls both back.
                context.SwapProposals.Add(proposal);
                await context.SaveChangesAsync(ct);

                var claimed = await context
                    .SwapRequests.Where(r =>
                        requestIds.Contains(r.Id)
                        && r.Status == SwapRequestStatus.Pending
                        && r.ProposalId == null
                    )
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(r => r.Status, SwapRequestStatus.InProposal)
                                .SetProperty(r => r.ProposalId, proposal.Id),
                        ct
                    );

                if (claimed != requestIds.Count)
                {
                    // Someone else claimed one of them first: give the rest back.
                    await transaction.RollbackAsync(ct);
                    continue;
                }

                await SwapNotifications.ProposalCreatedAsync(
                    notifications,
                    proposal.Participants.Select(p => p.StudentId).ToList(),
                    offeringLabel,
                    proposal.Id,
                    ct
                );
                await context.SaveChangesAsync(ct);

                await transaction.CommitAsync(ct);
                created++;
            }
        }

        return created;
    }
}
