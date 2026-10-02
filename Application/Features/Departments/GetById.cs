using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Users;
using System.Linq.Expressions;

namespace Application.Features.Departments;

public sealed class GetById(IAppDbContext context)
    : IResultRequestHandler<GetById.Query, GetById.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<Response>;

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required string Name { get; init; }
    };

    public static Expression<Func<Department, Response>> Selector =>
        d => new Response { Id = d.Id, Name = d.Name };

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default) =>
        await context.Departments.GetByIdAsync(query.Id, Selector, ct);
}
