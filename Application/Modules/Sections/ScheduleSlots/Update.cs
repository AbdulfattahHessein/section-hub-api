using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Common.Sections;
using Application.Common.Venues;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.ScheduleSlots;

public sealed class Update(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Update.Command, SlotSaveResponse>
{
    public sealed record Command(
        Guid Id,
        Guid VenueId,
        DayOfWeek DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime
    ) : IResultRequest<SlotSaveResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromScheduleSlotAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.VenueId).NotEmpty();
            RuleFor(x => x.DayOfWeek).IsInEnum();
            RuleFor(x => x.EndTime)
                .GreaterThan(x => x.StartTime)
                .WithMessage("وقت النهاية يجب أن يكون بعد وقت البداية.");
        }
    }

    public async Task<Result<SlotSaveResponse>> Handle(
        Command command,
        CancellationToken ct = default
    )
    {
        var slot = await context.SectionScheduleSlots.GetByIdAsync(command.Id, ct);

        if (!await context.Sections.CanTeachSectionAsync(context, userContext, slot.SectionId, ct))
            return User.Errors.Forbidden();

        if (!await context.Venues.AnyAsync(x => x.Id == command.VenueId, ct))
            return Venue.Errors.NotFound(command.VenueId);

        // A clash is reported, not refused: see SlotClashes for why the guard became a warning.
        var clashes = await context.FindSlotClashesAsync(
            slot.SectionId,
            command.VenueId,
            command.DayOfWeek,
            command.StartTime,
            command.EndTime,
            excludeSlotId: command.Id,
            ct: ct
        );

        slot.VenueId = command.VenueId;
        slot.DayOfWeek = command.DayOfWeek;
        slot.StartTime = command.StartTime;
        slot.EndTime = command.EndTime;

        await context.SaveChangesAsync(ct);

        return new SlotSaveResponse(slot.Id, clashes);
    }
}
