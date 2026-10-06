using Domain.Modules.Identity;

namespace Application.Authentication;

public interface IUserContext
{
    Guid UserId { get; }
    bool IsAuthenticated { get; }
    IReadOnlyList<string> Roles { get; }
    public string? FullName { get; }
    bool IsAdmin { get; }
    UserType UserType { get; }
}
