using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Grading.GradeChanges;

public sealed class GetGradeChanges(
    IGradeChangeLog log,
    IAppDbContext context,
    IUserContext userContext
)
    : IResultRequestHandler<GetGradeChanges.Query, GradeChangePage>
{
    public sealed record Query(
        Guid? CourseOfferingId,
        Guid? StudentId,
        Guid? AssessmentItemId,
        DateTimeOffset? From,
        DateTimeOffset? To,
        Guid? ChangedBy = null,
        int Page = 1,
        int PageSize = 25
    ) : IResultRequest<GradeChangePage>;

    public async Task<Result<GradeChangePage>> Handle(Query query, CancellationToken ct = default)
    {
        // The permission says who may read the history at all; this decides which rows. An
        // administrator sees everything, a member of staff sees the courses they teach, and a
        // holder with no teaching role (a student, if the role were ever given the permission)
        // sees only their own changes.
        IReadOnlyCollection<Guid>? allowed = null;
        var studentScope = query.StudentId;

        if (!userContext.IsAdmin)
        {
            var sectionIds = context.TeachingSectionIds(userContext);
            var offerings =
                sectionIds is null
                    ? []
                    : await context
                        .Sections.Where(s => sectionIds.Contains(s.Id))
                        .Select(s => s.CourseOfferingId)
                        .Distinct()
                        .ToListAsync(ct);

            if (offerings.Count > 0)
                allowed = offerings;
            else
                studentScope = userContext.UserId;
        }

        var page = await log.ReadAsync(
            query.CourseOfferingId,
            allowed,
            studentScope,
            query.AssessmentItemId,
            query.From,
            query.To,
            query.ChangedBy,
            query.Page,
            query.PageSize,
            ct
        );

        return Result<GradeChangePage>.Success(page);
    }
}
