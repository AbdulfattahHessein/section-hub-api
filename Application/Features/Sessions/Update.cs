using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sessions;

public sealed class Update(IAppDbContext context)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(
        Guid Id,
        Guid VenueId,
        DateOnly Date,
        TimeOnly StartTime,
        TimeOnly EndTime,
        SessionStatus Status,
        string? ChangeReason
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromSessionAsync(db, Id, ct);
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

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var session = await context.ActualSectionSessions.GetByIdAsync(command.Id, ct);

        if (!await context.Venues.AnyAsync(x => x.Id == command.VenueId, ct))
            return Venue.Errors.NotFound(command.VenueId);

        if (
            command.Status != SessionStatus.Scheduled
            && string.IsNullOrWhiteSpace(command.ChangeReason)
        )
            return ActualSectionSession.Errors.ChangeReasonRequired();

        session.VenueId = command.VenueId;
        session.Date = command.Date;
        session.StartTime = command.StartTime;
        session.EndTime = command.EndTime;
        session.Status = command.Status;
        session.ChangeReason = string.IsNullOrWhiteSpace(command.ChangeReason)
            ? null
            : command.ChangeReason.Trim();

        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
