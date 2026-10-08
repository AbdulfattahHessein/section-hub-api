using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sections;

public sealed class RemoveTA(IAppDbContext context)
    : IResultRequestHandler<RemoveTA.Command, BaseResponse>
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

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var staff = await context
            .SectionStaff.Where(x => x.SectionId == command.SectionId)
            .ToListAsync(ct);

        var assignment = staff.SingleOrDefault(x => x.TA_UserId == command.TA_UserId);
        if (assignment is null)
            return new NotFoundError("SectionStaff.NotFound", "هذا المعيد غير مسند لهذا السكشن.");

        if (staff.Count == 1)
            return new ValidationError("SectionStaff.LastStaff", "لا يمكن إزالة آخر معيد من السكشن.");

        if (assignment.IsPrimary && staff.All(x => x.TA_UserId == assignment.TA_UserId || !x.IsPrimary))
            return SectionStaff.Errors.PrimaryRequired();

        context.SectionStaff.Remove(assignment);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(command.SectionId);
    }
}
