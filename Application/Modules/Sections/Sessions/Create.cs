using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Common.Venues;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sessions;

public sealed class Create(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        Guid SectionId,
        int WeekNumber,
        Guid? VenueId,
        DateOnly Date,
        TimeOnly? StartTime,
        TimeOnly? EndTime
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

        if (!await context.Sections.CanTeachSectionAsync(context, userContext, section.Id, ct))
            return Domain.Modules.Identity.User.Errors.Forbidden();

        var primary = section.Staff.SingleOrDefault(x => x.IsPrimary);
        if (primary is null)
            return SectionStaff.Errors.PrimaryRequired();

        if (
            await context.ActualSectionSessions.AnyAsync(
                x =>
                    x.SectionId == command.SectionId
                    && x.WeekNumber == command.WeekNumber
                    && x.Status != SessionStatus.Cancelled,
                ct
            )
        )
            return ActualSectionSession.Errors.DuplicateWeekSession(command.WeekNumber);

        var slot = section
            .ScheduleSlots.OrderBy(x => x.DayOfWeek)
            .ThenBy(x => x.StartTime)
            .FirstOrDefault();
        var venueId = command.VenueId ?? slot?.VenueId;
        if (venueId is null)
            return new ValidationError("Session.VenueRequired", "يجب تحديد القاعة.");

        if (!await context.Venues.AnyAsync(x => x.Id == venueId.Value, ct))
            return Venue.Errors.NotFound(venueId.Value);

        var start = command.StartTime ?? slot?.StartTime ?? new TimeOnly(8, 0);
        var end = command.EndTime ?? slot?.EndTime ?? new TimeOnly(10, 0);

        if (await context.HasSessionConflictAsync(venueId.Value, command.Date, start, end, ct: ct))
            return SectionScheduleSlot.Errors.VenueConflict();

        var session = new ActualSectionSession
        {
            SectionId = section.Id,
            WeekNumber = command.WeekNumber,
            VenueId = venueId.Value,
            Date = command.Date,
            StartTime = start,
            EndTime = end,
            OriginalTA_Id = primary.TA_UserId,
            EffectiveTA_Id = primary.TA_UserId,
            Status = SessionStatus.Scheduled,
        };

        context.ActualSectionSessions.Add(session);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
