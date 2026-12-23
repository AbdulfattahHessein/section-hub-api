using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Auth;

/// <summary>
/// Exchanges a refresh token for a new short access token. The refresh token is
/// rotated on every use; presenting an already-rotated one is treated as theft and
/// ends every session of that user.
/// </summary>
public sealed class Refresh(
    IAppDbContext context,
    ITokenProvider tokens,
    ICookieService cookies
) : IResultRequestHandler<Refresh.Command, Refresh.Response>
{
    public sealed record Command : IResultRequest<Response>;

    public sealed record Response(
        Guid Id,
        string Name,
        string Email,
        UserType UserType,
        IReadOnlyList<string> Roles
    );

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        var raw = cookies.ReadRefresh();
        if (string.IsNullOrWhiteSpace(raw))
            return RefreshToken.Errors.Invalid();

        var hash = tokens.Hash(raw);

        var stored = await context
            .RefreshTokens.Include(r => r.User)
                .ThenInclude(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
            .SingleOrDefaultAsync(r => r.TokenHash == hash, ct);

        var now = DateTimeOffset.UtcNow;

        if (stored is null)
        {
            cookies.DeleteRefresh();
            cookies.DeleteToken();
            return RefreshToken.Errors.Invalid();
        }

        if (stored.RevokedAt is not null)
        {
            // A rotated token came back: it leaked. End the whole family.
            await context
                .RefreshTokens.Where(r => r.UserId == stored.UserId && r.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevokedAt, now), ct);

            cookies.DeleteRefresh();
            cookies.DeleteToken();
            return RefreshToken.Errors.Invalid();
        }

        if (stored.ExpiresAt < now || !stored.User.IsActive)
        {
            cookies.DeleteRefresh();
            cookies.DeleteToken();
            return stored.User.IsActive ? RefreshToken.Errors.Invalid() : User.Errors.Inactive();
        }

        var next = tokens.GenerateRefresh();
        stored.RevokedAt = now;
        stored.ReplacedByHash = next.Hash;

        context.RefreshTokens.Add(
            new RefreshToken
            {
                UserId = stored.UserId,
                TokenHash = next.Hash,
                ExpiresAt = next.ExpiresAt,
            }
        );

        var roles = stored.User.UserRoles.Select(x => x.Role.Name).ToList().AsReadOnly();
        var access = tokens.Generate(stored.User, roles);

        cookies.SaveToken(access, tokens.GetExpiresAt());
        cookies.SaveRefresh(next.Token, next.ExpiresAt);

        await context.SaveChangesAsync(ct);

        return new Response(
            stored.User.Id,
            stored.User.Name,
            stored.User.Email,
            stored.User.UserType,
            roles
        );
    }
}
