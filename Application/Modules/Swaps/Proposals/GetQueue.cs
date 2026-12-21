using Application.Common.CQRS;
using Application.Common.Pagination;
using Application.Database;
using Domain.Common;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Proposals;

/// <summary>The administrator queue: proposals with their participants and sections.</summary>
public sealed class GetQueue(IAppDbContext context)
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

        if (query.Status.HasValue)
            proposals = proposals.Where(p => p.Status == query.Status.Value);

        return await proposals
            .OrderBy(p => p.CreatedAt)
            .Select(p => new Response
            {
                Id = p.Id,
                Status = p.Status,
                CourseOfferingId = p.CourseOfferingId,
                CourseCode = p.CourseOffering.Course.Code,
                CourseTitle = p.CourseOffering.Course.Title,
                CreatedAt = p.CreatedAt,
                ExpiresAt = p.ExpiresAt,
                ParticipantCount = p.Participants.Count,
                ConfirmedCount = p.Participants.Count(x =>
                    x.Response == SwapParticipantResponse.Confirmed
                ),
                Participants = p
                    .Participants.OrderBy(x => x.Student.Name)
                    .Select(x => new ParticipantDto(
                        x.StudentId,
                        x.Student.Name,
                        x.Student.UniversityCode ?? string.Empty,
                        x.FromSection.SectionNumber,
                        x.ToSection.SectionNumber,
                        x.Response
                    ))
                    .ToList(),
            })
            .ToPagedListAsync(query.Page, query.PageSize, ct);
    }
}
