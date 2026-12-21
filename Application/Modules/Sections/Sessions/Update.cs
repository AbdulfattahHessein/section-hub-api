using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Common.Venues;
using Application.Database;
using Application.Database.Extensions;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sessions;

public sealed class Update(IAppDbContext context, IUserContext userContext, INotificationDispatcher notifications)
    : IResultRequestHandler<Update.Command>
{
    public sealed record Command(
        Guid Id,
        Guid VenueId,
        DateOnly Date,
        TimeOnly StartTime,
        TimeOnly EndTime,
        SessionStatus Status,
        string? ChangeReason
    ) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSessionAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.VenueId).NotEmpty();
            RuleFor(x => x.Status).IsInEnum();
            RuleFor(x => x.EndTime)
                .GreaterThan(x => x.StartTime)
                .WithMessage("وقت النهاية يجب أن يكون بعد وقت البداية.");
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var session = await context
            .ActualSectionSessions.WhereAccessible(userContext)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);
        if (session is null)
            return User.Errors.Forbidden();

        var venueName = await context
            .Venues.Where(x => x.Id == command.VenueId)
            .Select(x => (string?)x.Name)
            .SingleOrDefaultAsync(ct);

        if (venueName is null)
            return Venue.Errors.NotFound(command.VenueId);

        if (
            command.Status != SessionStatus.Scheduled
            && string.IsNullOrWhiteSpace(command.ChangeReason)
        )
            return ActualSectionSession.Errors.ChangeReasonRequired();

        // Cancelled sessions free the venue — only live bookings can conflict.
        if (
            command.Status != SessionStatus.Cancelled
            && await context.HasSessionConflictAsync(
                command.VenueId,
                command.Date,
                command.StartTime,
                command.EndTime,
                excludeSessionId: command.Id,
                ct: ct
            )
        )
            return SectionScheduleSlot.Errors.VenueConflict();

        // A request that changes nothing is not worth announcing: the message is about the
        // change, not about the save.
        var changed =
            session.VenueId != command.VenueId
            || session.Date != command.Date
            || session.StartTime != command.StartTime
            || session.EndTime != command.EndTime
            || session.Status != command.Status;

        session.VenueId = command.VenueId;
        session.Date = command.Date;
        session.StartTime = command.StartTime;
        session.EndTime = command.EndTime;
        session.Status = command.Status;
        session.ChangeReason = string.IsNullOrWhiteSpace(command.ChangeReason)
            ? null
            : command.ChangeReason.Trim();

        if (changed)
            await SessionNotifications.SessionChangedAsync(
                context,
                notifications,
                session,
                await SessionNotifications.SectionNumberAsync(context, session.SectionId, ct),
                venueName,
                ct
            );

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
