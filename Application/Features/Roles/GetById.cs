using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Roles;

public sealed class GetById(IAppDbContext context)
    : IResultRequestHandler<GetById.Query, GetById.Response>
{
    public sealed record Query(Guid Id) : IResultRequest<Response>;

    public sealed record PermissionDto(Guid Id, string Name, string DisplayName);

    public sealed record Response(
        Guid Id,
        string Name,
        string? Description,
        bool CanEnroll,
        bool CanTeach,
        bool CanLead,
        IReadOnlyList<PermissionDto> Permissions
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var role = await context
            .Roles.Where(x => x.Id == query.Id)
            .Select(x => new Response(
                x.Id,
                x.Name,
                x.Description,
                x.CanEnroll,
                x.CanTeach,
                x.CanLead,
                x.RolePermissions
                    .Select(rp => new PermissionDto(
                        rp.Permission.Id,
                        rp.Permission.Name,
                        rp.Permission.DisplayName
                    ))
                    .ToList()
            ))
            .SingleOrDefaultAsync(ct);

        if (role is null)
            return Role.Errors.NotFound(query.Id);

        return role;
    }
}
