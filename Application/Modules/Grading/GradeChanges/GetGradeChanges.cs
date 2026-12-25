using Application.Common.CQRS;
using Domain.Common;

namespace Application.Modules.Grading.GradeChanges;

public sealed class GetGradeChanges(IGradeChangeLog log)
    : IResultRequestHandler<GetGradeChanges.Query, GradeChangePage>
{
    public sealed record Query(
        Guid? CourseOfferingId,
        Guid? StudentId,
        Guid? AssessmentItemId,
        DateTimeOffset? From,
        DateTimeOffset? To,
        int Page = 1,
        int PageSize = 25
    ) : IResultRequest<GradeChangePage>;

    public async Task<Result<GradeChangePage>> Handle(Query query, CancellationToken ct = default)
    {
        var page = await log.ReadAsync(
            query.CourseOfferingId,
            query.StudentId,
            query.AssessmentItemId,
            query.From,
            query.To,
            query.Page,
            query.PageSize,
            ct
        );

        return Result<GradeChangePage>.Success(page);
    }
}
