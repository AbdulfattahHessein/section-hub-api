using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Modules.Swaps.Common;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Proposals;

/// <summary>
/// A participant declines. The proposal is cancelled as a whole - a ring with one
/// unwilling student cannot execute - the decliner's request is closed, and the
/// others go back to Pending so they can be matched again.
/// </summary>
public sealed class Reject(
    IAppDbContext context,
    IUserContext userContext,
    INotificationDispatcher notifications
) : IResultRequestHandler<Reject.Command>
{
    public sealed record Command(Guid ProposalId) : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var proposal = await context
            .SwapProposals.Include(p => p.Participants)
            .Include(p => p.Requests)
            .Include(p => p.CourseOffering)
                .ThenInclude(o => o.Course)
            .SingleOrDefaultAsync(p => p.Id == command.ProposalId, ct);

        if (proposal is null)
            return SwapProposal.Errors.NotFound(command.ProposalId);

        var me = proposal.Participants.SingleOrDefault(x =>
            x.StudentId == userContext.UserId
        );
        if (me is null)
            return SwapProposal.Errors.NotParticipant();

        if (proposal.Status != SwapProposalStatus.AwaitingStudents)
            return SwapProposal.Errors.NotAwaitingStudents();

        if (proposal.ExpiresAt < DateTimeOffset.UtcNow)
            return SwapProposal.Errors.Expired();

        if (me.Response != SwapParticipantResponse.Pending)
            return SwapProposal.Errors.AlreadyResponded();

        var now = DateTimeOffset.UtcNow;
        me.Response = SwapParticipantResponse.Rejected;
        me.RespondedAt = now;

        proposal.Status = SwapProposalStatus.Cancelled;

        foreach (var request in proposal.Requests)
        {
            // The student who said no is done with this request; everyone else
            // is released back into the pool.
            request.Status =
                request.StudentId == me.StudentId
                    ? SwapRequestStatus.Rejected
                    : SwapRequestStatus.Pending;
            request.ProposalId = null;
        }

        await context.SaveChangesAsync(ct);

        var others = proposal
            .Participants.Where(p => p.StudentId != me.StudentId)
            .Select(p => p.StudentId)
            .ToList();

        await SwapNotifications.ProposalCancelledAsync(
            notifications,
            others,
            proposal.CourseOffering.Course.Code,
            proposal.Id,
            ct
        );
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
