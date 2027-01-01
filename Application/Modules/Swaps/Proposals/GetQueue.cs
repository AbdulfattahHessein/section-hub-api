using Application.Authentication;
using Application.Common.CQRS;
using Application.Common.Pagination;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Proposals;

/// <summary>The review queue: proposals in the courses the caller teaches.</summary>
public sealed class GetQueue(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetQueue.Query, PagedList<GetQueue.Response>>
{
    public sealed record Query(SwapProposalStatus? Status) : PagedRequest<Response>;

    public sealed record ParticipantDto(
        Guid StudentId,
        string StudentName,
        string UniversityCode,
        string FromSectionNumber,
        string ToSectionNumber,
        SwapParticipantResponse Response
    );

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required SwapProposalStatus Status { get; init; }
        public required Guid CourseOfferingId { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required DateTimeOffset CreatedAt { get; init; }
        public required DateTimeOffset ExpiresAt { get; init; }
        public required int ParticipantCount { get; init; }
        public required int ConfirmedCount { get; init; }
        public required List<ParticipantDto> Participants { get; init; }
    }

    public async Task<Result<PagedList<Response>>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var proposals = context.SwapProposals.AsQueryable();

        // A review queue is a teaching tool, not a faculty-wide feed: a TA reviews the swaps of
        // his own sections, and the offering lead those of his course. Only an administrator
        // (scope null) sees every proposal.
        var scope = context.TeachingOfferingIds(userContext);
        if (scope is not null)
            proposals = proposals.Where(p => scope.Contains(p.CourseOfferingId));

        if (query.Status.HasValue)
            proposals = proposals.Where(p => p.Status == query.Status.Value);

        // Scalars for the page, participants stitched after - the paged-collection
        // projection is the shape EF mis-materialises (see the sections list fix).
        var page = await proposals
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .Select(p => new
            {
                p.Id,
                p.Status,
                p.CourseOfferingId,
                CourseCode = p.CourseOffering.Course.Code,
                CourseTitle = p.CourseOffering.Course.Title,
                p.CreatedAt,
                p.ExpiresAt,
                ParticipantCount = p.Participants.Count,
                ConfirmedCount = p.Participants.Count(x =>
                    x.Response == SwapParticipantResponse.Confirmed
                ),
            })
            .ToPagedListAsync(query.Page, query.PageSize, ct);

        var ids = page.Items.Select(x => x.Id).ToList();

        var participants = await context
            .SwapProposalParticipants.Where(x => ids.Contains(x.ProposalId))
            .Select(x => new
            {
                x.ProposalId,
                x.StudentId,
                StudentName = x.Student.Name,
                UniversityCode = x.Student.UniversityCode ?? string.Empty,
                FromSectionNumber = x.FromSection.SectionNumber,
                ToSectionNumber = x.ToSection.SectionNumber,
                x.Response,
            })
            .ToListAsync(ct);

        var items = page
            .Items.Select(x => new Response
            {
                Id = x.Id,
                Status = x.Status,
                CourseOfferingId = x.CourseOfferingId,
                CourseCode = x.CourseCode,
                CourseTitle = x.CourseTitle,
                CreatedAt = x.CreatedAt,
                ExpiresAt = x.ExpiresAt,
                ParticipantCount = x.ParticipantCount,
                ConfirmedCount = x.ConfirmedCount,
                Participants = participants
                    .Where(participant => participant.ProposalId == x.Id)
                    .OrderBy(participant => participant.StudentName)
                    .Select(participant => new ParticipantDto(
                        participant.StudentId,
                        participant.StudentName,
                        participant.UniversityCode,
                        participant.FromSectionNumber,
                        participant.ToSectionNumber,
                        participant.Response
                    ))
                    .ToList(),
            })
            .ToList();

        return new PagedList<Response>(
            items,
            page.Pagination.TotalCount,
            page.Pagination.PageNumber,
            page.Pagination.PageSize
        );
    }
}
