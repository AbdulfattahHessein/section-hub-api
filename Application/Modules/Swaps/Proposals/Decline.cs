using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Application.Modules.Swaps.Common;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Proposals;

/// <summary>An administrator declines a fully confirmed proposal; its requests return to the pool.</summary>
public sealed class Decline(
    IAppDbContext context,
    IUserContext userContext,
    INotificationDispatcher notifications
) : IResultRequestHandler<Decline.Command>
{
    public sealed record Command(Guid ProposalId) : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var proposal = await context
            .SwapProposals.Include(p => p.Requests)
            .Include(p => p.Participants)
            .Include(p => p.CourseOffering)
                .ThenInclude(o => o.Course)
            .SingleOrDefaultAsync(p => p.Id == command.ProposalId, ct);

        if (proposal is null)
            return SwapProposal.Errors.NotFound(command.ProposalId);

        // Declining ends a student's swap in a course: same course scope as approving it.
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

        proposal.Status = SwapProposalStatus.Rejected;

        foreach (var request in proposal.Requests)
        {
            request.Status = SwapRequestStatus.Pending;
            request.ProposalId = null;
        }

        await context.SaveChangesAsync(ct);

        await SwapNotifications.ProposalCancelledAsync(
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
