using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;

namespace Domain.Modules.Swaps;

/// <summary>One participant's answer to a proposal.</summary>
public enum SwapParticipantResponse
{
    Pending = 1,
    Confirmed = 2,
    Rejected = 3,
}

/// <summary>
/// One student's place in a proposal: where they leave from, where they move to,
/// and whether they accepted. Keyed by (proposal, student), like an enrolment.
/// </summary>
public sealed partial class SwapProposalParticipant
{
    public Guid ProposalId { get; set; }
    public Guid StudentId { get; set; }
    public Guid FromSectionId { get; set; }
    public Guid ToSectionId { get; set; }
    public SwapParticipantResponse Response { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }

    public SwapProposal Proposal { get; set; } = null!;
    public User Student { get; set; } = null!;
    public Section FromSection { get; set; } = null!;
    public Section ToSection { get; set; } = null!;
}
