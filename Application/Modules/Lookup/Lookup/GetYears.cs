using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Lookup.Lookup;

public sealed class GetYears(IAppDbContext context)
    : IResultRequestHandler<GetYears.Query, List<GetYears.Option>>
{
    public sealed record Query : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, string Name, bool IsActive, bool IsArchived);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .AcademicYears.OrderByDescending(x => x.StartDate)
            .Select(x => new Option(x.Id, x.Name, x.IsActive, x.IsArchived))
            .ToListAsync(ct);
}
