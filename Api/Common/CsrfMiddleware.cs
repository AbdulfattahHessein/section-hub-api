using System.Security.Cryptography;

namespace Api.Common;

/// <summary>
/// Double-submit CSRF defence for the cookie-authenticated API. The browser gets a random
/// token in a readable cookie; every state-changing /api request has to echo it in a header.
/// A cross-site page can make the browser send the cookie, but it cannot read it to fill the
/// header, so the forged write is refused before it reaches a controller.
/// </summary>
public sealed class CsrfMiddleware(RequestDelegate next)
{
    public const string CookieName = "XSRF-TOKEN";
    public const string HeaderName = "X-XSRF-TOKEN";

    private static readonly string[] UnsafeMethods = ["POST", "PUT", "PATCH", "DELETE"];

    public async Task InvokeAsync(HttpContext context)
    {
        var cookie = context.Request.Cookies[CookieName];

        if (string.IsNullOrEmpty(cookie))
        {
            cookie = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');

            context.Response.Cookies.Append(
                CookieName,
                cookie,
                new CookieOptions
                {
                    // Readable by the app's own script on purpose: it is the value the script
                    // echoes back. It carries no authority of its own.
                    HttpOnly = false,
                    Secure = context.Request.IsHttps,
                    SameSite = SameSiteMode.Lax,
                    Path = "/",
                    IsEssential = true,
                }
            );
        }

        var path = context.Request.Path;
        var isApi = path.StartsWithSegments("/api");
        var unsafeMethod = UnsafeMethods.Contains(context.Request.Method, StringComparer.OrdinalIgnoreCase);

        if (isApi && unsafeMethod)
        {
            var header = context.Request.Headers[HeaderName].ToString();

            if (!string.IsNullOrEmpty(cookie) && !CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.UTF8.GetBytes(cookie),
                    System.Text.Encoding.UTF8.GetBytes(header)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsJsonAsync(
                    ApiResponse.Failure("انتهت صلاحية رمز الحماية. أعد تحميل الصفحة وحاول مرة أخرى.")
                );
                return;
            }
        }

        await next(context);
    }
}
