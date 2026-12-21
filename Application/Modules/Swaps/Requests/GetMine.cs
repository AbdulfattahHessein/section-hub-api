using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Requests;

/// <summary>
/// The caller's own requests, newest first, with the sections they name and -
/// while a request waits - its place in the offering's FIFO queue.
/// </summary>
public sealed class GetMine(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetMine.Query, List<GetMine.Response>>
{
    public sealed record Query : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required Guid FromSectionId { get; init; }
        public required string FromSectionNumber { get; init; }
        public required Guid ToSectionId { get; init; }
        public required string ToSectionNumber { get; init; }
        public required SwapRequestStatus Status { get; init; }
        public Guid? ProposalId { get; init; }
        public required DateTimeOffset CreatedAt { get; init; }
        public required DateTimeOffset ExpiresAt { get; init; }

        /// <summary>1 = oldest waiting request of the offering. Null when not waiting.</summary>
        public int? PriorityRank { get; init; }

        /// <summary>How many requests are waiting in the same offering.</summary>
        public int? PriorityTotal { get; init; }
    }

    public async Task<Result<List<Response>>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var me = userContext.UserId;

        var mine = await context
            .SwapRequests.Where(r => r.StudentId == me)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new
            {
                r.Id,
                r.CourseOfferingId,
                CourseCode = r.CourseOffering.Course.Code,
                CourseTitle = r.CourseOffering.Course.Title,
                FromSectionId = r.FromSectionId,
                FromSectionNumber = r.FromSection.SectionNumber,
                ToSectionId = r.ToSectionId,
                ToSectionNumber = r.ToSection.SectionNumber,
                r.Status,
                r.ProposalId,
                r.CreatedAt,
                r.ExpiresAt,
            })
            .ToListAsync(ct);

        // The queue the matcher prioritises: waiting requests of the same
        // offering, oldest first. One request per student per offering, so the
        // index is the student's position.
        var offeringIds = mine
            .Where(x => x.Status == SwapRequestStatus.Pending)
            .Select(x => x.CourseOfferingId)
            .Distinct()
            .ToList();

        var queue = await context
            .SwapRequests.Where(r =>
                r.Status == SwapRequestStatus.Pending
                && offeringIds.Contains(r.CourseOfferingId)
            )
            .OrderBy(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .Select(r => new { r.Id, r.CourseOfferingId })
            .ToListAsync(ct);

        var idsByOffering = queue
            .GroupBy(q => q.CourseOfferingId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToList());

        return mine
            .Select(x =>
            {
                var position =
                    idsByOffering.TryGetValue(x.CourseOfferingId, out var ids)
                        ? ids.IndexOf(x.Id)
                        : -1;

                return new Response
                {
                    Id = x.Id,
                    CourseCode = x.CourseCode,
                    CourseTitle = x.CourseTitle,
                    FromSectionId = x.FromSectionId,
                    FromSectionNumber = x.FromSectionNumber,
                    ToSectionId = x.ToSectionId,
                    ToSectionNumber = x.ToSectionNumber,
                    Status = x.Status,
                    ProposalId = x.ProposalId,
                    CreatedAt = x.CreatedAt,
                    ExpiresAt = x.ExpiresAt,
                    PriorityRank = position >= 0 ? position + 1 : null,
                    PriorityTotal = position >= 0 ? idsByOffering[x.CourseOfferingId].Count : null,
                };
            })
            .ToList();
    }
}
