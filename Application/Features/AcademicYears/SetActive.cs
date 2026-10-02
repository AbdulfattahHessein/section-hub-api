using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.AcademicYears;

public sealed class SetActive(IAppDbContext context)
    : IResultRequestHandler<SetActive.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var year = await context.AcademicYears.GetByIdAsync(command.Id, ct);

        if (year.IsArchived)
            return AcademicYear.Errors.AlreadyArchived();

        await context
            .AcademicYears.Where(x => x.IsActive && x.Id != year.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.IsActive, false), ct);

        year.IsActive = true;
        await context.SaveChangesAsync(ct);

        return new BaseResponse(year.Id);
    }
}
