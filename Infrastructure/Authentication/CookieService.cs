using Application.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Infrastructure.Authentication;

public sealed class CookieService(IHttpContextAccessor httpContextAccessor, IWebHostEnvironment env)
    : ICookieService
{
    public const string AccessTokenCookieName = "access_token";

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

    private CookieOptions CreateOptions(DateTimeOffset? expires = null)
    {
        var isProduction = env.IsProduction();

        var oprions = new CookieOptions
        {
            Path = "/",
            HttpOnly = true,
            Secure = isProduction,
            SameSite = isProduction ? SameSiteMode.None : SameSiteMode.Lax,
            Expires = expires,
            IsEssential = true,
        };

        if (isProduction)
            oprions.Extensions.Add("Partitioned");

        return oprions;
    }
}
