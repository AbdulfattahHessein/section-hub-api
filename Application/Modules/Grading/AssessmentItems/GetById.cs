using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Grading.AssessmentItems;

public sealed class GetById(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Result<GetAll.Response>> Handle(Query query, CancellationToken ct = default)
    {
        var item = await context
            .AssessmentItems.Where(x => x.Id == query.Id)
            .Select(GetAll.Selector)
            .SingleOrDefaultAsync(ct);

        if (item is null)
            return AssessmentItem.Errors.NotFound(query.Id);

        // The list's row scope, for the same reason: knowing an id is not knowing the course.
        var scope = context.RelatedOfferingIds(userContext);
        if (scope is not null && !await scope.Where(id => id == item.CourseOfferingId).AnyAsync(ct))
            return User.Errors.Forbidden();

        return item;
    }
}
