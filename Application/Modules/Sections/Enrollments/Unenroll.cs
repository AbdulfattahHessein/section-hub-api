using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Enrollments;

public sealed class Unenroll(IAppDbContext context) : IResultRequestHandler<Unenroll.Command>
{
    public sealed record Command(Guid SectionId, Guid StudentId)
        : IResultRequest,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSectionAsync(db, SectionId, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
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

        // Attendance and grade records tied to past sessions remain for auditing and are not deleted.
        context.SectionEnrollments.Remove(enrollment);
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
