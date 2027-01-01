using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.SectionNotices;

public sealed class GetById(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Result<GetAll.Response>> Handle(Query query, CancellationToken ct = default)
    {
        // Same relation scope as the list: knowing an id is not knowing the section.
        var notices = context.SectionNotices.Where(x => x.Id == query.Id);

        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null)
            notices = notices.Where(x => scope.Contains(x.SectionId));

        var notice = await notices.Select(GetAll.Selector).SingleOrDefaultAsync(ct);

        if (notice is not null)
            return notice;

        var exists = await context.SectionNotices.AnyAsync(x => x.Id == query.Id, ct);

        return exists ? User.Errors.Forbidden() : SectionNotice.Errors.NotFound(query.Id);
    }
}
