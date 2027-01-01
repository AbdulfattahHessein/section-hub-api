using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Application.Modules.Sections.Enrollments;
using Application.Modules.Swaps.Common;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Proposals;

/// <summary>
/// Administrator approval: the only place a swap actually moves students.
/// </summary>
/// <remarks>
/// Everything happens inside one transaction: revalidate every participant's
/// enrolment, apply every move, flip every status, then commit once. A failure
/// anywhere leaves the assignments exactly as they were - the participants stay
/// pending and nothing is half-moved. The proposal's rowversion makes two
/// simultaneous approvals impossible, and a delete or insert that loses the race
/// surfaces as a concurrency exception mapped to a domain error.
/// </remarks>
public sealed class Approve(
    IAppDbContext context,
    IUserContext userContext,
    INotificationDispatcher notifications
)
    : IResultRequestHandler<Approve.Command>
{
    public sealed record Command(Guid ProposalId) : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        var proposal = await context
            .SwapProposals.Include(p => p.Participants)
            .Include(p => p.Requests)
            .Include(p => p.CourseOffering)
                .ThenInclude(o => o.Course)
            .SingleOrDefaultAsync(p => p.Id == command.ProposalId, ct);

        if (proposal is null)
            return SwapProposal.Errors.NotFound(command.ProposalId);

        // Approving moves students: it needs the same course scope as writing a grade there.
        // The permission says a TA may review swaps; this says whose.
        if (
            !await context.Sections.CanAccessOfferingAsync(
                context,
                userContext,
                proposal.CourseOfferingId,
                ct
            )
        )
            return User.Errors.Forbidden();

        if (proposal.Status != SwapProposalStatus.AwaitingAdmin)
            return SwapProposal.Errors.NotAwaitingAdmin();

        if (proposal.Participants.Any(p => p.Response != SwapParticipantResponse.Confirmed))
            return SwapProposal.Errors.NotAllConfirmed();

        if (proposal.ExpiresAt < DateTimeOffset.UtcNow)
        {
            // Same release the worker performs, done here so the caller learns why.
            proposal.Status = SwapProposalStatus.Expired;
            foreach (var request in proposal.Requests)
            {
                request.Status = SwapRequestStatus.Pending;
                request.ProposalId = null;
            }
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return SwapProposal.Errors.Expired();
        }

        var moves = proposal
            .Participants.Select(p => new EnrollmentMove(p.StudentId, p.FromSectionId, p.ToSectionId))
            .ToList();

        // Revalidate and move inside the transaction: the request may be hours old
        // and the roster may have changed since. The section module owns the rows.
        var outcome = await context.MoveAsync(moves, ct);
        if (outcome == MoveOutcome.StaleAssignment)
            return SwapProposal.Errors.StaleAssignment();
        if (outcome == MoveOutcome.AlreadyEnrolled)
            return SwapProposal.Errors.AlreadyEnrolled();

        proposal.Status = SwapProposalStatus.Executed;
        foreach (var request in proposal.Requests)
            request.Status = SwapRequestStatus.Fulfilled;

        try
        {
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            return SwapProposal.Errors.ConcurrentChange();
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(ct);
            return SwapProposal.Errors.ConcurrentChange();
        }

        // After the commit: a notification cannot be recalled if the swap were rolled back.
        await SwapNotifications.ProposalExecutedAsync(
            notifications,
            proposal.Participants.Select(p => p.StudentId).ToList(),
            proposal.CourseOffering.Course.Code,
            proposal.Id,
            ct
        );
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
