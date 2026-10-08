using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sessions;

public sealed class Substitute(IAppDbContext context)
    : IResultRequestHandler<Substitute.Command, BaseResponse>
{
    public sealed record Command(Guid Id, Guid SubstituteTA_Id, string ChangeReason)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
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
            RuleFor(x => x.SubstituteTA_Id).NotEmpty();
            RuleFor(x => x.ChangeReason).NotEmpty().MaximumLength(500);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var session = await context.ActualSectionSessions.GetByIdAsync(command.Id, ct);

        var ta = await context
            .Users.Include(x => x.UserRoles)
            .ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == command.SubstituteTA_Id, ct);

        if (ta is null || !ta.IsActive || ta.UserType != UserType.TeachingAssistant)
            return SectionStaff.Errors.InvalidTA();

        session.EffectiveTA_Id = ta.Id;
        session.ChangeReason = $"معيد بديل ({ta.Name}): {command.ChangeReason.Trim()}";

        await context.SaveChangesAsync(ct);

        return new BaseResponse(session.Id);
    }
}
