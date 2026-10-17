using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.ScheduleSlots;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        Guid SectionId,
        Guid VenueId,
        DayOfWeek DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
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

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        if (!await context.Sections.AnyAsync(x => x.Id == command.SectionId, ct))
            return Section.Errors.NotFound(command.SectionId);

        if (!await context.Venues.AnyAsync(x => x.Id == command.VenueId, ct))
            return Venue.Errors.NotFound(command.VenueId);

        if (
            await HasOverlapAsync(
                context,
                null,
                command.VenueId,
                command.DayOfWeek,
                command.StartTime,
                command.EndTime,
                ct
            )
        )
            return SectionScheduleSlot.Errors.VenueConflict();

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

        return new BaseResponse(slot.Id);
    }

    internal static Task<bool> HasOverlapAsync(
        IAppDbContext context,
        Guid? excludeSlotId,
        Guid venueId,
        DayOfWeek day,
        TimeOnly start,
        TimeOnly end,
        CancellationToken ct
    )
    {
        var query = context.SectionScheduleSlots.Where(x =>
            x.VenueId == venueId && x.DayOfWeek == day && x.StartTime < end && start < x.EndTime
        );

        if (excludeSlotId.HasValue)
            query = query.Where(x => x.Id != excludeSlotId.Value);

        return query.AnyAsync(ct);
    }
}
