using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.AcademicYears;

public sealed class GetStats(IAppDbContext context)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record Response(int Total = 0, int ActiveCount = 0, int ArchivedCount = 0);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var total = await context.AcademicYears.CountAsync(ct);

        if (total == 0)
            return new Response();

        var active = await context.AcademicYears.CountAsync(x => x.IsActive, ct);
        var archived = await context.AcademicYears.CountAsync(x => x.IsArchived, ct);

        return new Response(total, active, archived);
    }
}
