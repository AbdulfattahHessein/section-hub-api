using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Venues;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var venue = await context.Venues.SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (venue is null)
            return Venue.Errors.NotFound(command.Id);

        if (await context.SectionScheduleSlots.AnyAsync(x => x.VenueId == command.Id, ct))
            return new ValidationError(
                "Venue.HasScheduleSlots",
                "لا يمكن حذف المكان لأنه مستخدم في جداول سكاشن."
            );

        if (await context.ActualSectionSessions.AnyAsync(x => x.VenueId == command.Id, ct))
            return new ValidationError(
                "Venue.HasSessions",
                "لا يمكن حذف المكان لأنه مستخدم في جلسات منفذة."
            );

        context.Venues.Remove(venue);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(venue.Id);
    }
}
