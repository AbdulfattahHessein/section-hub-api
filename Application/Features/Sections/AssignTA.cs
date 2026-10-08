using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sections;

public sealed class AssignTA(IAppDbContext context)
    : IResultRequestHandler<AssignTA.Command, BaseResponse>
{
    public sealed record Command(Guid SectionId, Guid TA_UserId, bool IsPrimary)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromSectionAsync(db, SectionId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SectionId).NotEmpty();
            RuleFor(x => x.TA_UserId).NotEmpty();
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        if (!await context.Sections.AnyAsync(x => x.Id == command.SectionId, ct))
            return Section.Errors.NotFound(command.SectionId);

        var ta = await context
            .Users.Include(x => x.UserRoles)
            .ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == command.TA_UserId, ct);

        if (ta is null || !ta.IsActive || ta.UserType != UserType.TeachingAssistant)
            return SectionStaff.Errors.InvalidTA();

        if (
            await context.SectionStaff.AnyAsync(
                x => x.SectionId == command.SectionId && x.TA_UserId == command.TA_UserId,
                ct
            )
        )
            return SectionStaff.Errors.AlreadyAssigned();

        if (command.IsPrimary)
        {
            await context
                .SectionStaff.Where(x => x.SectionId == command.SectionId && x.IsPrimary)
                .ExecuteUpdateAsync(x => x.SetProperty(s => s.IsPrimary, false), ct);
        }

        context.SectionStaff.Add(
            new SectionStaff
            {
                SectionId = command.SectionId,
                TA_UserId = command.TA_UserId,
                IsPrimary = command.IsPrimary,
            }
        );
        await context.SaveChangesAsync(ct);

        return new BaseResponse(command.SectionId);
    }
}
