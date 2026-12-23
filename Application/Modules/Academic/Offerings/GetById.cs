using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.Offerings;

public sealed class GetById(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Result<GetAll.Response>> Handle(Query query, CancellationToken ct = default)
    {
        var offering = await context
            .CourseOfferings.Where(x => x.Id == query.Id)
            .Select(GetAll.Selector)
            .SingleOrDefaultAsync(ct);

        if (offering is null)
            return CourseOffering.Errors.NotFound(query.Id);

        // Same row scope as the list: knowing an id is not knowing the offering.
        if (!userContext.IsAdmin)
        {
            var me = userContext.UserId;

            var visible = await context
                .CourseOfferings.Where(x => x.Id == query.Id)
                .AnyAsync(
                    x =>
                        x.LeadInstructorId == me
                        || context.Sections.Any(s =>
                            s.CourseOfferingId == x.Id && s.Staff.Any(st => st.TA_UserId == me)
                        ),
                    ct
                );

            if (!visible)
                return User.Errors.Forbidden();
        }

        return offering;
    }
    }
