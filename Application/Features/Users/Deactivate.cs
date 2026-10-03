using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;

namespace Application.Features.Users;

public sealed class Deactivate(IAppDbContext context)
    : IResultRequestHandler<Deactivate.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var user = await context.Users.GetByIdAsync(command.Id, ct);

        user.IsActive = false;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(user.Id);
    }
}
