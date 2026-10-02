using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Curriculum;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Application.Features.CurriculumResources;

public sealed class GetAll(IAppDbContext context)
    : IResultRequestHandler<GetAll.Query, List<GetAll.Response>>
{
    public sealed record Query(Guid? CurriculumWeekId, TargetAudience? TargetAudience)
        : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid CurriculumWeekId { get; init; }
        public required string Title { get; init; }
        public required ResourceType ResourceType { get; init; }
        public required string Url { get; init; }
        public required TargetAudience TargetAudience { get; init; }
    };

    public static Expression<Func<CurriculumResource, Response>> Selector =>
        r => new Response
        {
            Id = r.Id,
            CurriculumWeekId = r.CurriculumWeekId,
            Title = r.Title,
            ResourceType = r.ResourceType,
            Url = r.Url,
            TargetAudience = r.TargetAudience,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var resources = context.CurriculumResources.AsQueryable();

        if (query.CurriculumWeekId.HasValue)
            resources = resources.Where(x => x.CurriculumWeekId == query.CurriculumWeekId.Value);
        if (query.TargetAudience.HasValue)
            resources = resources.Where(x => x.TargetAudience == query.TargetAudience.Value);

        return await resources.OrderBy(x => x.Title).Select(Selector).ToListAsync(ct);
    }
}
