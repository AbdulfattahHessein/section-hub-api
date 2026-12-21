using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Modules.Swaps.Common;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Proposals;

/// <summary>
/// One participant accepts. The proposal moves to the administrator queue only when
/// every participant has accepted - a single confirmation changes nothing on its own.
/// </summary>
public sealed class Confirm(
    IAppDbContext context,
    IUserContext userContext,
    SwapSettings settings,
    INotificationDispatcher notifications
) : IResultRequestHandler<Confirm.Command>
{
    public sealed record Command(Guid ProposalId) : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var proposal = await context
            .SwapProposals.Include(p => p.Participants)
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

        var now = DateTimeOffset.UtcNow;
        if (proposal.ExpiresAt < now)
            return SwapProposal.Errors.Expired();

        if (me.Response != SwapParticipantResponse.Pending)
            return SwapProposal.Errors.AlreadyResponded();

        me.Response = SwapParticipantResponse.Confirmed;
        me.RespondedAt = now;

        if (proposal.Participants.All(p => p.Response == SwapParticipantResponse.Confirmed))
        {
            proposal.Status = SwapProposalStatus.AwaitingAdmin;
            proposal.ExpiresAt = now.AddHours(settings.AdminApprovalHours);

            var admins = await context
                .UserRoles.Where(ur => ur.Role.Name == Role.Names.Admin)
                .Select(ur => ur.UserId)
                .ToListAsync(ct);

            await notifications.NotifyManyAsync(
                admins,
                Domain.Modules.Notifications.NotificationType.Swap,
                "اقتراح تبديل جاهز للمراجعة",
                $"أكّد كل المشاركين اقتراح التبديل في {proposal.CourseOffering.Course.Code} — بانتظار قرار الإدارة.",
                proposal.Id,
                nameof(SwapProposal),
                ct
            );
        }

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
