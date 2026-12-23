using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Auth;

/// <summary>
/// Ends the session server-side: the refresh token is revoked (so it cannot mint a
/// new access token) and both cookies are cleared. Anonymous on purpose - a stale
/// cookie still has to be cleared.
/// </summary>
public sealed class Logout(IAppDbContext context, ITokenProvider tokens, ICookieService cookies)
    : IResultRequestHandler<Logout.Command>
{
    public sealed record Command : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var raw = cookies.ReadRefresh();

        if (!string.IsNullOrWhiteSpace(raw))
        {
            var hash = tokens.Hash(raw);
            await context
                .RefreshTokens.Where(r => r.TokenHash == hash && r.RevokedAt == null)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(r => r.RevokedAt, DateTimeOffset.UtcNow),
                    ct
                );
        }

        cookies.DeleteRefresh();
        cookies.DeleteToken();

        return Result.Success();
    }
}
