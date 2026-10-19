using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sections;

public sealed class GetStats(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    /// <summary>Same filters as GetAll — unpaged, so counters mirror the visible filters.</summary>
    public sealed record Query(
        Guid? CourseOfferingId,
        Guid? TermId,
        string? SearchTerm,
        Guid? VenueId,
        Guid? TAUserId,
        bool? IsFull
    ) : ISectionFilter, IResultRequest<Response>;

    public sealed record Response(int Total = 0, int Capacity = 0, int Enrolled = 0);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var sections = context.Sections.ApplyFilters(query, context, userContext);

        var total = await sections.CountAsync(ct);

        if (total == 0)
            return new Response();

        var capacity = await sections.SumAsync(x => x.MaxCapacity, ct);
        var sectionIds = sections.Select(x => x.Id);
        var enrolled = await context.SectionEnrollments.CountAsync(
            e => sectionIds.Contains(e.SectionId),
            ct
        );

        return new Response(total, capacity, enrolled);
    }
}
