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

        // The SPA is served by this API (one origin) and needs nothing cross-site, but the
        // Capacitor wrapper does: its WebView runs the bundle on its own origin
        // (https://localhost on Android, capacitor://localhost on iOS), so the session
        // cookie is cross-site there and a Lax cookie is simply dropped. Production is
        // HTTPS-only, so None + Secure is the pair that works for both the web app and the
        // wrapper. Development stays Lax: browsers reject a Secure cookie over plain HTTP,
        // which would break every local login.
        var oprions = new CookieOptions
        {
            Path = refresh ? RefreshPath : "/",
            HttpOnly = true,
            Secure = isProduction,
            SameSite = isProduction ? SameSiteMode.None : SameSiteMode.Lax,
            Expires = expires,
            IsEssential = true,
        };

        return oprions;
    }
    }
