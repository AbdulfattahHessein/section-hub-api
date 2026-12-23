using Application.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Infrastructure.Authentication;

public sealed class CookieService(IHttpContextAccessor httpContextAccessor, IWebHostEnvironment env)
    : ICookieService
{
    public const string AccessTokenCookieName = "access_token";
    public const string RefreshTokenCookieName = "refresh_token";

    /// <summary>Refresh tokens are only ever presented to the auth endpoints.</summary>
    private const string RefreshPath = "/api/auth";

    public void SaveToken(string token, DateTimeOffset expires)
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null)
            return;

        httpContext.Response.Cookies.Append(AccessTokenCookieName, token, CreateOptions(expires));
    }

    public void DeleteToken()
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null)
            return;

        httpContext.Response.Cookies.Delete(AccessTokenCookieName, CreateOptions());
    }

    public void SaveRefresh(string token, DateTimeOffset expires)
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null)
            return;

        httpContext.Response.Cookies.Append(
            RefreshTokenCookieName,
            token,
            CreateOptions(expires, refresh: true)
        );
    }

    public void DeleteRefresh()
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null)
            return;

        httpContext.Response.Cookies.Delete(RefreshTokenCookieName, CreateOptions(refresh: true));
    }

    public string? ReadRefresh() =>
        httpContextAccessor.HttpContext?.Request.Cookies[RefreshTokenCookieName];

    private CookieOptions CreateOptions(DateTimeOffset? expires = null, bool refresh = false)
    {
        var isProduction = env.IsProduction();

        // SameSite=Lax in every environment: the SPA is served by this API (one
        // origin), so no cross-site cookie is ever needed - and Lax is what keeps a
        // cross-site form post from carrying the session (CSRF). If the front is ever
        // deployed on another origin, this has to become None + Secure again, and a
        // CSRF token becomes mandatory.
        var oprions = new CookieOptions
        {
            Path = refresh ? RefreshPath : "/",
            HttpOnly = true,
            Secure = isProduction,
            SameSite = SameSiteMode.Lax,
            Expires = expires,
            IsEssential = true,
        };

        return oprions;
    }
}
