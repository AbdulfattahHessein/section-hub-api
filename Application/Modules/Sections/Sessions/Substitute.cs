using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sessions;

public sealed class Substitute(
    IAppDbContext context,
    IUserContext userContext,
    INotificationDispatcher notifications
) : IResultRequestHandler<Substitute.Command>
{
    public sealed record Command(Guid Id, Guid SubstituteTA_Id, string ChangeReason)
        : IResultRequest,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSessionAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.SubstituteTA_Id).NotEmpty();
            RuleFor(x => x.ChangeReason).NotEmpty().MaximumLength(500);
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var session = await context
            .ActualSectionSessions.WhereAccessible(userContext)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);
        if (session is null)
            return User.Errors.Forbidden();

        var ta = await context
            .Users.Include(x => x.UserRoles)
                .ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == command.SubstituteTA_Id, ct);

        if (ta is null || !ta.IsActive || ta.UserType != UserType.TeachingAssistant)
            return SectionStaff.Errors.InvalidTA();

        // Handing the session to the TA who already owns it changes nothing worth announcing.
        var replaced = session.EffectiveTA_Id != ta.Id;

        session.EffectiveTA_Id = ta.Id;
        session.ChangeReason = $"معيد بديل ({ta.Name}): {command.ChangeReason.Trim()}";

        if (replaced)
            await SessionNotifications.SubstituteAssignedAsync(
                context,
                notifications,
                session,
                await SessionNotifications.SectionNumberAsync(context, session.SectionId, ct),
                ta.Id,
                ta.Name,
                command.ChangeReason.Trim(),
                ct
            );

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
