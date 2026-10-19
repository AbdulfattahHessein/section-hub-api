using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Permissions;

public sealed class GetStats(IAppDbContext context)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record Response(
        int Total = 0,
        int ViewCount = 0,
        int CreateCount = 0,
        int UpdateCount = 0,
        int DeleteCount = 0,
        int OtherCount = 0
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var total = await context.Permissions.CountAsync(ct);

        if (total == 0)
            return new Response();

        var actionCountsDic = await context
            .Permissions.GroupBy(x => x.Action)
            .Select(g => new { Action = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Action, x => x.Count, ct);

        var view = actionCountsDic.GetValueOrDefault("view");
        var create = actionCountsDic.GetValueOrDefault("create");
        var update = actionCountsDic.GetValueOrDefault("update");
        var delete = actionCountsDic.GetValueOrDefault("delete");

        return new Response(
            total,
            view,
            create,
            update,
            delete,
            total - view - create - update - delete
        );
    }
}
