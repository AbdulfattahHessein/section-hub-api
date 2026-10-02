using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;

namespace Application.Features.Departments;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var department = await context.Departments.GetByIdAsync(command.Id, ct);

        context.Departments.Remove(department);

        await context.SaveChangesAsync(ct);

        return new BaseResponse(command.Id);
    }
}
