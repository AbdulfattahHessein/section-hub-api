using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Terms;

public sealed class SetCurrent(IAppDbContext context)
    : IResultRequestHandler<SetCurrent.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var term = await context.Terms.GetByIdAsync(command.Id, ct);

        await context
            .Terms.Where(x => x.IsCurrent && x.Id != term.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(t => t.IsCurrent, false), ct);

        term.IsCurrent = true;
        await context.SaveChangesAsync(ct);

        return new BaseResponse(term.Id);
    }
}
