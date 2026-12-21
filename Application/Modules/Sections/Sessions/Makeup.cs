using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Common.Venues;
using Application.Database;
using Application.Database.Extensions;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sessions;

public sealed class Makeup(IAppDbContext context, IUserContext userContext, INotificationDispatcher notifications)
    : IResultRequestHandler<Makeup.Command, BaseResponse>
{
    public sealed record Command(
        Guid SectionId,
        int WeekNumber,
        Guid VenueId,
        DateOnly Date,
        TimeOnly StartTime,
        TimeOnly EndTime,
        string ChangeReason,
        Guid? MakeupForSessionId = null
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

        if (!await context.Sections.CanTeachSectionAsync(context, userContext, section.Id, ct))
            return Domain.Modules.Identity.User.Errors.Forbidden();

        var primary = section.Staff.SingleOrDefault(x => x.IsPrimary);
        if (primary is null)
            return SectionStaff.Errors.PrimaryRequired();

        var venueName = await context
            .Venues.Where(x => x.Id == command.VenueId)
            .Select(x => (string?)x.Name)
            .SingleOrDefaultAsync(ct);

        if (venueName is null)
            return Venue.Errors.NotFound(command.VenueId);

        // Conflict check: the venue is booked by another session on the same day and time.
        if (
            await context.HasSessionConflictAsync(
                command.VenueId,
                command.Date,
                command.StartTime,
                command.EndTime,
                ct: ct
            )
        )
            return SectionScheduleSlot.Errors.VenueConflict();

        var session = new ActualSectionSession
        {
            SectionId = section.Id,
            WeekNumber = command.WeekNumber,
            VenueId = command.VenueId,
            Date = command.Date,
            StartTime = command.StartTime,
            EndTime = command.EndTime,
            OriginalTA_Id = primary.TA_UserId,
            EffectiveTA_Id = primary.TA_UserId,
            Status = SessionStatus.Makeup,
            ChangeReason = command.ChangeReason.Trim(),
        };

        int? compensatedWeek = null;
        if (command.MakeupForSessionId is { } originalId)
        {
            var original = await context.ActualSectionSessions.SingleOrDefaultAsync(
                x => x.Id == originalId && x.SectionId == section.Id,
                ct
            );

            if (original is null)
                return ActualSectionSession.Errors.MakeupTargetNotFound(originalId);

            if (!original.CanBeCompensated)
                return ActualSectionSession.Errors.MakeupOfMakeup();

            if (
                await context.ActualSectionSessions.AnyAsync(
                    x => x.MakeupForSessionId == originalId,
                    ct
                )
            )
                return ActualSectionSession.Errors.AlreadyCompensated();

            session.MakeupForSessionId = originalId;
            compensatedWeek = original.WeekNumber;
        }

        // A makeup shares the week of the meeting it stands in for, so it is judged by
        // the same one-live-session-per-week rule as a regular one. The session being
        // compensated is excluded: it may still be live (a rescheduled meeting).
        var liveInWeek = context.ActualSectionSessions.Where(x =>
            x.SectionId == section.Id
            && x.WeekNumber == command.WeekNumber
            && x.Status != SessionStatus.Cancelled
        );

        if (command.MakeupForSessionId is { } compensatedId)
            liveInWeek = liveInWeek.Where(x => x.Id != compensatedId);

        if (await liveInWeek.AnyAsync(ct))
            return ActualSectionSession.Errors.DuplicateWeekSession(command.WeekNumber);

        context.ActualSectionSessions.Add(session);

        await SessionNotifications.MakeupScheduledAsync(
            context,
            notifications,
            session,
            section.SectionNumber,
            venueName,
            compensatedWeek,
            ct
        );

        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
