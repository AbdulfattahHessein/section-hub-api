using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;

namespace Application.Features.Offerings;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var offering = await context.CourseOfferings.GetByIdAsync(command.Id, ct);

        context.CourseOfferings.Remove(offering);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(offering.Id);
    }
}
