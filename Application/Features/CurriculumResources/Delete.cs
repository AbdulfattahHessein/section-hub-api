using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;

namespace Application.Features.CurriculumResources;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var resource = await context.CurriculumResources.GetByIdAsync(command.Id, ct);

        context.CurriculumResources.Remove(resource);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(resource.Id);
    }
}
