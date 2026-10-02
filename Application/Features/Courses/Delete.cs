using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Courses;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var course = await context
            .Courses.Include(x => x.Offerings)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (course is null)
            return Course.Errors.NotFound(command.Id);

        if (course.Offerings.Count != 0)
            return new ValidationError(
                "Course.HasOfferings",
                "لا يمكن حذف المقرر لأنه مطروح في فصول دراسية."
            );

        context.Courses.Remove(course);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(course.Id);
    }
}
