using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sessions;

public sealed class Delete(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Delete.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSessionAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var session = await context
            .ActualSectionSessions.WhereAccessible(userContext)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);
        if (session is null)
        {
            // A session that does not exist at all is a 404; one that exists outside my
            // scope is a 403. Reporting both as forbidden hid the difference.
            var exists = await context.ActualSectionSessions.AnyAsync(x => x.Id == command.Id, ct);

            return exists
                ? User.Errors.Forbidden()
                : ActualSectionSession.Errors.NotFound(command.Id);
        }

        // Sessions carrying evidence (attendance/grades/bonus) are history:
        // cancel them instead of deleting.
        if (
            await context.AttendanceRecords.AnyAsync(
                x => x.ActualSectionSessionId == session.Id,
                ct
            )
            || await context.StudentGradeRecords.AnyAsync(
                x => x.ActualSectionSessionId == session.Id,
                ct
            )
            || await context.StudentBonusRecords.AnyAsync(
                x => x.ActualSectionSessionId == session.Id,
                ct
            )
        )
            return new ValidationError(
                "Session.HasRecords",
                "لا يمكن حذف جلسة عليها حضور أو درجات مسجلة — قم بإلغائها بدلاً من ذلك."
            );

        // A makeup points at its original. Deleting the original must not take the makeup with
        // it (that meeting may still happen), so the link is cleared here, in the same unit of
        // work — the self-reference itself is NO ACTION.
        var makeups = await context
            .ActualSectionSessions.Where(x => x.MakeupForSessionId == session.Id)
            .ToListAsync(ct);

        foreach (var makeup in makeups)
            makeup.MakeupForSessionId = null;

        context.ActualSectionSessions.Remove(session);
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
    }
