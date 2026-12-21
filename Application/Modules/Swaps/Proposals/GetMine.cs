using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Proposals;

/// <summary>Proposals the caller takes part in, with everyone's sections and answers.</summary>
public sealed class GetMine(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetMine.Query, List<GetMine.Response>>
{
    public sealed record Query : IResultRequest<List<Response>>;

    public sealed record ParticipantDto(
        Guid StudentId,
        string StudentName,
        string FromSectionNumber,
        string ToSectionNumber,
        SwapParticipantResponse Response
    );

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required SwapProposalStatus Status { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required DateTimeOffset CreatedAt { get; init; }
        public required DateTimeOffset ExpiresAt { get; init; }
        public required SwapParticipantResponse MyResponse { get; init; }
        public required List<ParticipantDto> Participants { get; init; }
    }

    public async Task<Result<List<Response>>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var me = userContext.UserId;

        return await context
            .SwapProposals.Where(p => p.Participants.Any(x => x.StudentId == me))
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new Response
            {
                Id = p.Id,
                Status = p.Status,
                CourseCode = p.CourseOffering.Course.Code,
                CourseTitle = p.CourseOffering.Course.Title,
                CreatedAt = p.CreatedAt,
                ExpiresAt = p.ExpiresAt,
                MyResponse = p
                    .Participants.Where(x => x.StudentId == me)
                    .Select(x => x.Response)
                    .First(),
                Participants = p
                    .Participants.OrderBy(x => x.Student.Name)
                    .Select(x => new ParticipantDto(
                        x.StudentId,
                        x.Student.Name,
                        x.FromSection.SectionNumber,
                        x.ToSection.SectionNumber,
                        x.Response
                    ))
                    .ToList(),
            })
            .ToListAsync(ct);
    }
}
