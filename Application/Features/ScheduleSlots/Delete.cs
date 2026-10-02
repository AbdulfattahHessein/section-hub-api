using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;

namespace Application.Features.ScheduleSlots;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var slot = await context.SectionScheduleSlots.GetByIdAsync(command.Id, ct);

        context.SectionScheduleSlots.Remove(slot);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(slot.Id);
    }
}
