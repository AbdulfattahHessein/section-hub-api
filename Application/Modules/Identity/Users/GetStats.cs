using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

public sealed class GetStats(IAppDbContext context)
    : IResultRequestHandler<GetStats.Query, GetStats.Response>
{
    public sealed record Query() : IResultRequest<Response>;

    public sealed record Response(
        int Total = 0,
        int Active = 0,
        int Inactive = 0,
        int StaffCount = 0,
        int AssistantsCount = 0,
        int StudentsCount = 0
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var visible = context.Users.Where(x => x.DeletedAtUtc == null);
        var total = await visible.CountAsync(ct);

        if (total == 0)
            return new Response();

        var active = await visible.CountAsync(x => x.IsActive, ct);

        var userTypeCountsDic = await visible
            .GroupBy(x => x.UserType)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        return new Response(
            total,
            active,
            total - active,
            userTypeCountsDic.GetValueOrDefault(UserType.Professor),
            userTypeCountsDic.GetValueOrDefault(UserType.TeachingAssistant),
            userTypeCountsDic.GetValueOrDefault(UserType.Student)
        );
    }
}
