using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;

namespace Application.Modules.Grading.AssessmentItems;

public sealed class Delete(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Delete.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromAssessmentItemAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var item = await context.AssessmentItems.GetByIdAsync(command.Id, ct);

        if (!await context.Sections.CanAccessOfferingAsync(context, userContext, item.CourseOfferingId, ct))
            return User.Errors.Forbidden();

        // Grades recorded on this item cascade along with it.
        context.AssessmentItems.Remove(item);
        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
