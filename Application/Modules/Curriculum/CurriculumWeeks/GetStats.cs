using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Curriculum.CurriculumWeeks;

public sealed class GetStats(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    public sealed record Query(Guid? CourseOfferingId) : IResultRequest<Response>;

    public sealed record Response(int Total = 0, int PublishedCount = 0, int DraftCount = 0);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var weeks = context.CurriculumWeeks.AsQueryable();

        if (query.CourseOfferingId.HasValue)
            weeks = weeks.Where(x => x.CourseOfferingId == query.CourseOfferingId.Value);

        // Same relation scope as the list — the counters must not out-reach the rows.
        var scope = context.RelatedOfferingIds(userContext);
        if (scope is not null)
            weeks = weeks.Where(x => scope.Contains(x.CourseOfferingId));

        var total = await weeks.CountAsync(ct);

        if (total == 0)
            return new Response();

        var published = await weeks.CountAsync(x => x.IsPublished, ct);

        return new Response(total, published, total - published);
    }
    }
