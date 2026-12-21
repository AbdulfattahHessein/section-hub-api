using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sections;

public sealed class Delete(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Delete.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSectionAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var section = await context.Sections.SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (section is null)
            return Section.Errors.NotFound(command.Id);

        if (!await context.Sections.CanTeachSectionAsync(context, userContext, section.Id, ct))
            return User.Errors.Forbidden();

        if (await context.ActualSectionSessions.AnyAsync(x => x.SectionId == command.Id, ct))
            return new ValidationError(
                "Section.HasSessions",
                "لا يمكن حذف السكشن لأنه يحتوي على جلسات منفذة."
            );

        // Enrolments cascade with the section: deleting it would silently drop the
        // students' assignment (and their history) instead of asking first.
        if (await context.SectionEnrollments.AnyAsync(x => x.SectionId == command.Id, ct))
            return new ValidationError(
                "Section.HasEnrollments",
                "لا يمكن حذف السكشن لأنه يحتوي على طلاب مسكنين."
            );

        context.Sections.Remove(section);
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
