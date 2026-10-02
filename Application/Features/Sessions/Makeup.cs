using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sessions;

public sealed class Makeup(IAppDbContext context)
    : IResultRequestHandler<Makeup.Command, BaseResponse>
{
    public sealed record Command(
        Guid SectionId,
        int WeekNumber,
        Guid VenueId,
        DateOnly Date,
        TimeOnly StartTime,
        TimeOnly EndTime,
        Guid? EffectiveTA_Id,
        string ChangeReason
    ) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SectionId).NotEmpty();
            RuleFor(x => x.WeekNumber).GreaterThan(0);
            RuleFor(x => x.VenueId).NotEmpty();
            RuleFor(x => x.EndTime)
                .GreaterThan(x => x.StartTime)
                .WithMessage("وقت النهاية يجب أن يكون بعد وقت البداية.");
            RuleFor(x => x.ChangeReason).NotEmpty().MaximumLength(500);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var section = await context
            .Sections.Include(x => x.Staff)
            .SingleOrDefaultAsync(x => x.Id == command.SectionId, ct);

        if (section is null)
            return Section.Errors.NotFound(command.SectionId);

        var primary = section.Staff.SingleOrDefault(x => x.IsPrimary);
        if (primary is null)
            return SectionStaff.Errors.PrimaryRequired();

        if (!await context.Venues.AnyAsync(x => x.Id == command.VenueId, ct))
            return Venue.Errors.NotFound(command.VenueId);

        // Conflict Check: القاعة محجوزة لجلسة أخرى في نفس اليوم والوقت.
        if (
            await context.ActualSectionSessions.AnyAsync(
                x =>
                    x.VenueId == command.VenueId
                    && x.Date == command.Date
                    && x.StartTime < command.EndTime
                    && command.StartTime < x.EndTime
                    && x.Status != SessionStatus.Cancelled
                    && x.Status != SessionStatus.CancelledDueToHoliday,
                ct
            )
        )
            return SectionScheduleSlot.Errors.VenueConflict();

        var effectiveTA = command.EffectiveTA_Id ?? primary.TA_UserId;
        if (!section.Staff.Any(x => x.TA_UserId == effectiveTA))
            return SectionStaff.Errors.InvalidTA();

        var session = new ActualSectionSession
        {
            SectionId = section.Id,
            WeekNumber = command.WeekNumber,
            VenueId = command.VenueId,
            Date = command.Date,
            StartTime = command.StartTime,
            EndTime = command.EndTime,
            OriginalTA_Id = primary.TA_UserId,
            EffectiveTA_Id = effectiveTA,
            Status = SessionStatus.Makeup,
            ChangeReason = command.ChangeReason.Trim(),
        };

        context.ActualSectionSessions.Add(session);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
