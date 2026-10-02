using Domain.Modules.Identity;

namespace Application.Authentication;

public interface ITokenProvider
{
    string Generate(User user, IReadOnlyList<string> roles);
    DateTimeOffset GetExpiresAt();
}
