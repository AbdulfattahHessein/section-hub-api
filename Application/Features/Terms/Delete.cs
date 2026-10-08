using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Terms;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromTermAsync(db, Id, ct);
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var term = await context
            .Terms.Include(x => x.Offerings)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (term is null)
            return Term.Errors.NotFound(command.Id);

        if (term.Offerings.Count != 0)
            return new ValidationError(
                "Term.HasOfferings",
                "لا يمكن حذف الفصل الدراسي لأنه يحتوي على مواد مطروحة."
            );

        context.Terms.Remove(term);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(term.Id);
    }
}
