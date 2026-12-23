using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sections;

public sealed class GetById(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Result<GetAll.Response>> Handle(Query query, CancellationToken ct = default)
    {
        var section = await context
            .Sections.Where(x => x.Id == query.Id)
            .Select(GetAll.Selector)
            .SingleOrDefaultAsync(ct);

        if (section is null)
            return Section.Errors.NotFound(query.Id);

        // Same row scope as the list: knowing an id is not knowing the section.
        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null && !await scope.Where(id => id == query.Id).AnyAsync(ct))
            return User.Errors.Forbidden();

        return section;
    }
    }
