using Application.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Infrastructure.Authorization;

internal sealed class PermissionAuthorizationHandler(
    PermissionProvider permissionProvider,
    IUserContext userContext
) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement
    )
    {
        if (!userContext.IsAuthenticated)
            return;

        bool hasPermission = await permissionProvider.HasPermissionAsync(
            userContext.UserId,
            requirement.Permission
        );

        if (hasPermission)
            context.Succeed(requirement);
    }
}
