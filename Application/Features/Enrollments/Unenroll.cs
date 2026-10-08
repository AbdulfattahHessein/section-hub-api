using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Enrollments;

public sealed class Unenroll(IAppDbContext context)
    : IResultRequestHandler<Unenroll.Command, BaseResponse>
{
    public sealed record Command(Guid SectionId, Guid StudentId)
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
        var enrollment = await context.SectionEnrollments.SingleOrDefaultAsync(
            x => x.SectionId == command.SectionId && x.StudentId == command.StudentId,
            ct
        );

        if (enrollment is null)
            return new NotFoundError(
                "SectionEnrollment.NotFound",
                "هذا الطالب غير مسكن في هذا السكشن."
            );

        // سجلات الحضور والدرجات المرتبطة بالجلسات تبقى للتوثيق ولا تحذف.
        context.SectionEnrollments.Remove(enrollment);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(command.SectionId);
    }
}
