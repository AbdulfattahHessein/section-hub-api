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

        return session;
    }
}
