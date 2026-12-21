using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Application.Authentication;
using Domain.Modules.Identity;
using Infrastructure.Common;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Infrastructure.Authentication;

public sealed class JwtTokenProvider(IOptions<JwtSettingsOptions> jwtOptions) : ITokenProvider
{
    /// <summary>
    /// The credential version the token was minted for. Validated on every request against
    /// the user row, so changing a password (or deactivating the account) ends its sessions.
    /// </summary>
    public const string TokenVersionClaim = "TokenVersion";

    private readonly JwtSettingsOptions _jwtSettings = jwtOptions.Value;

    public string Generate(User user, IReadOnlyList<string> roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.Name),
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        claims.Add(new("UserType", user.UserType.ToString()));
        claims.Add(new(TokenVersionClaim, user.TokenVersion.ToString()));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTimeOffset.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes).UtcDateTime,
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public DateTimeOffset GetExpiresAt() =>
        DateTimeOffset.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes);
}
