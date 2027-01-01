using Application.Authentication;
using Domain.Modules.Identity;
using Microsoft.AspNetCore.Authorization;

namespace Infrastructure.Authorization;

/// <summary>
/// The student's own surface (<c>/api/me/*</c>): the endpoints a student page is allowed to call.
/// </summary>
/// <remarks>
/// This is a policy about who is calling, not about what they hold. A permission answers "may
/// this account read grades"; it cannot answer "is this the student's own page", because an
/// account can hold a staff permission and still be a student (a TA who is also enrolled, or an
/// administrator). Applying a staff permission to a student screen is what put staff data on a
/// student route in the first place, so the student surface refuses anyone whose user type is
/// not <see cref="UserType.Student"/> even when that account holds every permission.
/// </remarks>
public static class StudentOnly
{
    public const string PolicyName = "student-only";
}

internal sealed class StudentOnlyRequirement : IAuthorizationRequirement;

internal sealed class StudentOnlyHandler(IUserContext userContext)
    : AuthorizationHandler<StudentOnlyRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        StudentOnlyRequirement requirement
    )
    {
        if (userContext.IsAuthenticated && userContext.UserType == UserType.Student)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
