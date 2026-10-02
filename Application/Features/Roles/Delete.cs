using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Roles;

public sealed class Delete(IAppDbContext context)
    : IResultRequestHandler<Delete.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var role = await context
            .Roles.Include(x => x.UserRoles)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (role is null)
            return Role.Errors.NotFound(command.Id);

        if (
            role.Name == Role.Names.Admin
            || role.Name == Role.Names.LeadInstructor
            || role.Name == Role.Names.TA
            || role.Name == Role.Names.Student
        )
            return new ValidationError("Role.SystemRole", "لا يمكن حذف دور من أدوار النظام الأساسية.");

        if (role.UserRoles.Count != 0)
            return new ValidationError(
                "Role.HasUsers",
                "لا يمكن حذف الدور لأنه مسند لمستخدمين. انقل المستخدمين لدور آخر أولا."
            );

        context.Roles.Remove(role);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(role.Id);
    }
}
