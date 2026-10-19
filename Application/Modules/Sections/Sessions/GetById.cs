using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;

namespace Application.Modules.Sections.Sessions;

public sealed class GetById(IAppDbContext context)
    : IResultRequestHandler<GetById.Query, GetAll.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<GetAll.Response>;

    public async Task<Domain.Common.Result<GetAll.Response>> Handle(
        Query query,
        CancellationToken ct = default
    ) => await context.ActualSectionSessions.GetByIdAsync(query.Id, GetAll.Selector, ct);
}
