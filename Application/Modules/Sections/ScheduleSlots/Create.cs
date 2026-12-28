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

public sealed class Create(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Create.Command, SlotSaveResponse>
{
    public sealed record Command(
        Guid SectionId,
        Guid VenueId,
        DayOfWeek DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime
    ) : IResultRequest<SlotSaveResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSectionAsync(db, SectionId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SectionId).NotEmpty();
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
        if (!await context.Sections.AnyAsync(x => x.Id == command.SectionId, ct))
            return Section.Errors.NotFound(command.SectionId);

        // A permission says what; this says where: only the section's teachers (or an admin).
        if (!await context.Sections.CanTeachSectionAsync(context, userContext, command.SectionId, ct))
            return User.Errors.Forbidden();

        if (!await context.Venues.AnyAsync(x => x.Id == command.VenueId, ct))
            return Venue.Errors.NotFound(command.VenueId);

        // A clash is reported, not refused: see SlotClashes for why the guard became a warning.
        var clashes = await context.FindSlotClashesAsync(
            command.SectionId,
            command.VenueId,
            command.DayOfWeek,
            command.StartTime,
            command.EndTime,
            ct: ct
        );

        var slot = new SectionScheduleSlot
        {
            SectionId = command.SectionId,
            VenueId = command.VenueId,
            DayOfWeek = command.DayOfWeek,
            StartTime = command.StartTime,
            EndTime = command.EndTime,
        };

        context.SectionScheduleSlots.Add(slot);
        await context.SaveChangesAsync(ct);

        return new SlotSaveResponse(slot.Id, clashes);
    }
}
