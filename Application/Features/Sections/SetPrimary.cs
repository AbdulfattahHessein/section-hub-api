using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sections;

public sealed class SetPrimary(IAppDbContext context)
    : IResultRequestHandler<SetPrimary.Command, BaseResponse>
{
    public sealed record Command(Guid SectionId, Guid TA_UserId)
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
        var staff = await context
            .SectionStaff.Where(x => x.SectionId == command.SectionId)
            .ToListAsync(ct);

        var target = staff.SingleOrDefault(x => x.TA_UserId == command.TA_UserId);
        if (target is null)
            return new NotFoundError("SectionStaff.NotFound", "هذا المعيد غير مسند لهذا السكشن.");

        if (target.IsPrimary)
            return new BaseResponse(command.SectionId);

        foreach (var s in staff)
            s.IsPrimary = s.TA_UserId == command.TA_UserId;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(command.SectionId);
    }
}
