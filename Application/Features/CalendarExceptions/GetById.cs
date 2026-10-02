using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;

namespace Application.Features.CalendarExceptions;

public sealed class GetById(IAppDbContext context)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Domain.Common.Result<GetAll.Response>> Handle(
        Query query,
        CancellationToken ct = default
    ) => await context.AcademicCalendarExceptions.GetByIdAsync(query.Id, GetAll.Selector, ct);
}
