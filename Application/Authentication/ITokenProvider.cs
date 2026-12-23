using Domain.Modules.Identity;

namespace Application.Authentication;

public interface ITokenProvider
{
    string Generate(User user, IReadOnlyList<string> roles);
    DateTimeOffset GetExpiresAt();

    /// <summary>
    /// A new opaque refresh token: the raw value (cookie only) and the hash kept in
    /// the database, so a leaked database cannot mint sessions.
    /// </summary>
    (string Token, string Hash, DateTimeOffset ExpiresAt) GenerateRefresh();

    /// <summary>The stored form of a refresh token.</summary>
    string Hash(string token);
}
