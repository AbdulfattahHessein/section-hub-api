using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sections;

public sealed class GetStats(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    public sealed record Query(Guid? CourseOfferingId, Guid? TermId) : IResultRequest<Response>;

    public sealed record Response(int Total = 0, int Capacity = 0, int Enrolled = 0);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var sections = context.Sections.AsQueryable();

        if (query.CourseOfferingId.HasValue)
            sections = sections.Where(x => x.CourseOfferingId == query.CourseOfferingId.Value);
        if (query.TermId.HasValue)
            sections = sections.Where(x => x.CourseOffering.TermId == query.TermId.Value);

        // نفس سكوب العلاقة بتاع GetAll: سكاشن أنا فيها — بدون أسماء أدوار.
        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null)
            sections = sections.Where(x => scope.Contains(x.Id));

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
