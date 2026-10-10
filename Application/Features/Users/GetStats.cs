using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Users;

public sealed class GetStats(IAppDbContext context)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record UserTypeCount(UserType UserType, int Count);

    public sealed record Response(
        int Total,
        int Active,
        int Inactive,
        IReadOnlyList<UserTypeCount> ByUserType
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var total = await context.Users.CountAsync(ct);

        if (total == 0)
            return new Response(0, 0, 0, []);

        var active = await context.Users.CountAsync(x => x.IsActive, ct);

        var userTypeCountsDic = await context
            .Users.GroupBy(x => x.UserType)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        var byUserType = Enum.GetValues<UserType>()
            .Where(u => u != UserType.None)
            .Select(s => new UserTypeCount(s, userTypeCountsDic.GetValueOrDefault(s)))
            .ToList();

        return new Response(total, active, total - active, byUserType);
    }
}
