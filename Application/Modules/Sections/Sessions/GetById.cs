using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sessions;

public sealed class GetById(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Result<GetAll.Response>> Handle(Query query, CancellationToken ct = default)
    {
        // Same row scope as the list: knowing an id is not knowing the session.
        var session = await context
            .ActualSectionSessions.WhereAccessible(userContext)
            .Where(x => x.Id == query.Id)
            .Select(GetAll.Selector)
            .SingleOrDefaultAsync(ct);

        if (session is null)
            return User.Errors.Forbidden();

        // The selector leaves the delivery state at its default; the list fills it afterwards.
        // A single session used to be handed back unfilled, so a closed past session read
        // "upcoming" here while the list called the same row "held".
        return GetAll.WithAttendanceState(session, DateOnly.FromDateTime(DateTime.UtcNow.Date));
    }
}
