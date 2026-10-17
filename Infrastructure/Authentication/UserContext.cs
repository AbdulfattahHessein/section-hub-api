using System.Security.Claims;
using Application.Authentication;
using Domain.Modules.Identity;
using Microsoft.AspNetCore.Http;

namespace Infrastructure.Authentication;

public sealed class UserContext(IHttpContextAccessor httpContextAccessor) : IUserContext
{
    public Guid UserId
    {
        get
        {
            var userIdClaim = httpContextAccessor.HttpContext?.User?.FindFirstValue(
                ClaimTypes.NameIdentifier
            );

            return Guid.TryParse(userIdClaim, out var userId)
                ? userId
                : throw new UnauthorizedAccessException();
        }
    }
    public string? FullName =>
        httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.Name)?.Value;

    public bool IsAuthenticated =>
        httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated ?? false;

    public IReadOnlyList<string> Roles =>
        httpContextAccessor
            .HttpContext?.User?.FindAll(ClaimTypes.Role)
            .Select(c => c.Value)
            .ToList()
            .AsReadOnly()
        ?? Array.Empty<string>().AsReadOnly();

    public bool IsAdmin => Roles.Contains(Role.Names.Admin);

    public UserType UserType =>
        httpContextAccessor.HttpContext?.User?.FindFirst("UserType") is { } claim
        && Enum.TryParse<UserType>(claim.Value, ignoreCase: true, out var userType)
            ? userType
            : throw new UnauthorizedAccessException();
}
