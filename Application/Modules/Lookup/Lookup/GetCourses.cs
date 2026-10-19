using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Lookup.Lookup;

public sealed class GetCourses(IAppDbContext context)
    : IResultRequestHandler<GetCourses.Query, List<GetCourses.Option>>
{
    public sealed record Query : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, string Code, string Title);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Courses.OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Title))
            .ToListAsync(ct);
}
