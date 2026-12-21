using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Requests;

/// <summary>Withdraws a request nobody has matched yet.</summary>
public sealed class Cancel(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Cancel.Command>
{
    public sealed record Command(Guid Id) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSwapRequestAsync(db, Id, ct);
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var request = await context.SwapRequests.SingleOrDefaultAsync(
            r => r.Id == command.Id && r.StudentId == userContext.UserId,
            ct
        );

        if (request is null)
            return SwapRequest.Errors.NotFound(command.Id);

        if (request.Status != SwapRequestStatus.Pending)
            return SwapRequest.Errors.NotCancellable();

        request.Status = SwapRequestStatus.Cancelled;

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
