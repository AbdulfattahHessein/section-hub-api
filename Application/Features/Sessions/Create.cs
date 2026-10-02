using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sessions;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        Guid SectionId,
        int WeekNumber,
        Guid? VenueId,
        DateOnly Date,
        TimeOnly? StartTime,
        TimeOnly? EndTime,
        Guid? EffectiveTA_Id
    ) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SectionId).NotEmpty();
            RuleFor(x => x.WeekNumber).GreaterThan(0);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var section = await context
            .Sections.Include(x => x.Staff)
            .Include(x => x.ScheduleSlots)
            .SingleOrDefaultAsync(x => x.Id == command.SectionId, ct);

        if (section is null)
            return Section.Errors.NotFound(command.SectionId);

        var primary = section.Staff.SingleOrDefault(x => x.IsPrimary);
        if (primary is null)
            return SectionStaff.Errors.PrimaryRequired();

        if (
            await context.ActualSectionSessions.AnyAsync(
                x =>
                    x.SectionId == command.SectionId
                    && x.WeekNumber == command.WeekNumber
                    && x.Status != SessionStatus.Cancelled
                    && x.Status != SessionStatus.CancelledDueToHoliday,
                ct
            )
        )
            return ActualSectionSession.Errors.DuplicateWeekSession(command.WeekNumber);

        var slot = section.ScheduleSlots.FirstOrDefault();
        var venueId = command.VenueId ?? slot?.VenueId;
        if (venueId is null)
            return new ValidationError("Session.VenueRequired", "يجب تحديد القاعة.");

        if (!await context.Venues.AnyAsync(x => x.Id == venueId.Value, ct))
            return Venue.Errors.NotFound(venueId.Value);

        var effectiveTA = command.EffectiveTA_Id ?? primary.TA_UserId;
        if (!section.Staff.Any(x => x.TA_UserId == effectiveTA))
            return SectionStaff.Errors.InvalidTA();

        var session = new ActualSectionSession
        {
            SectionId = section.Id,
            WeekNumber = command.WeekNumber,
            VenueId = venueId.Value,
            Date = command.Date,
            StartTime = command.StartTime ?? slot?.StartTime ?? new TimeOnly(8, 0),
            EndTime = command.EndTime ?? slot?.EndTime ?? new TimeOnly(10, 0),
            OriginalTA_Id = primary.TA_UserId,
            EffectiveTA_Id = effectiveTA,
            Status = SessionStatus.Scheduled,
        };

        context.ActualSectionSessions.Add(session);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
