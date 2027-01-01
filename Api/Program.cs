using Api;
using Api.Common;
using Api.Extensions;
using Application;
using Database;
using Infrastructure;
using Infrastructure.Services.Notifications;

var builder = WebApplication.CreateBuilder(args);

// Secrets stay out of the repository: appsettings.json is tracked, so any key kept in it is a key
// published. Values that are credentials — the JWT signing key, the SMTP password — live in this
// optional file, which .gitignore keeps untracked. It is optional so a fresh clone still starts,
// and a missing JWT secret fails loudly at startup (JwtSettingsOptions is validated on start)
// rather than minting tokens nothing can verify.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder
    .Services.AddApplication()
    .AddDatabase(builder.Configuration)
    .AddInfrastructure(builder.Configuration, builder.Environment)
    .AddApi();

var app = builder.Build();

app.UseCors("AllowClientApp");

// Early so every dynamic response body can be compressed.
app.UseResponseCompression();

app.UseExceptionHandler();

app.UseSecurityHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

// Hashed bundles (main-<hash>.js, chunk-<hash>.css, media/<icons>-<hash>.woff2)
// never change under a given name, so they are cached immutably for a year and
// repeat visits skip the download entirely. index.html is the one file that must
// always be revalidated, or a deploy would keep serving the stale bundle list.
var hashedAsset = new System.Text.RegularExpressions.Regex(
    @"-[A-Za-z0-9_-]{8,}$",
    System.Text.RegularExpressions.RegexOptions.Compiled
);

app.UseStaticFiles(
    new StaticFileOptions
    {
        OnPrepareResponse = ctx =>
        {
            var path = ctx.Context.Request.Path.Value ?? string.Empty;
            var headers = ctx.Context.Response.Headers;
            // Judge by the served file, not the request path: the SPA fallback
            // answers "/" and "/login" with index.html.
            var fileName = ctx.File.Name;

            if (fileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            {
                headers.CacheControl = "no-cache";
            }
            else if (
                path.StartsWith("/fonts/", StringComparison.OrdinalIgnoreCase)
                || hashedAsset.IsMatch(Path.GetFileNameWithoutExtension(fileName))
            )
            {
                headers.CacheControl = "public, max-age=31536000, immutable";
            }
        },
    }
);

// After authentication on purpose: the global limiter partitions by user when it
// can see one, and an IP-only window throttles a whole campus behind one NAT.
app.UseMiddleware<Api.Common.CsrfMiddleware>();

app.UseAuthentication();

// Development traffic is nothing like production traffic: hot reload, repeated app
// boots and E2E runs burn through the production windows and surface spurious 429s
// that look like real bugs. The limiter stays registered (so [EnableRateLimiting]
// metadata and configuration are identical everywhere), it just never runs on a
// developer machine.
if (!app.Environment.IsDevelopment())
{
    app.UseRateLimiter();
}

app.UseAuthorization();

app.UseApiDocs();

app.MapControllers();

// SPA fallback with an explicit no-cache. MapFallbackToFile serves through its
// own static-file pipeline and never sees the UseStaticFiles options above, so
// index.html would go out with no cache policy at all (heuristic caching of a
// stale bundle list after a deploy). Setting it here keeps deploys instant.
// An unknown API path is a 404, not the SPA's HTML with a 200: a client that asks for a
// route that does not exist must be able to tell that from a page. This sits before the SPA
// fallback so /api never falls through to index.html.
app.MapFallback(
    "/api/{**slug}",
    () =>
        Results.Json(
            // The address itself is wrong, which is a different answer from a domain 404 saying a
            // record does not exist. The code carries that difference; the sentence says it too,
            // so a wrong route is not read as a missing record.
            ApiResponse.Failure("المسار المطلوب غير موجود — تأكد من العنوان.", "Route.NotFound"),
            statusCode: StatusCodes.Status404NotFound
        )
);

app.MapFallback(async context =>
{
    var file = app.Environment.WebRootFileProvider.GetFileInfo("index.html");

    if (
        !file.Exists
        || (context.Request.Method != HttpMethods.Get && context.Request.Method != HttpMethods.Head)
    )
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    context.Response.ContentType = "text/html";
    context.Response.Headers.CacheControl = "no-cache";
    await context.Response.SendFileAsync(file);
});

app.MapHub<NotificationHub>("/hubs/notifications");

app.MapHealthChecks("/health");

await app.ApplyDatabaseAutoMigrationAsync();

await app.ApplyDemoDataResetAsync();

await app.ApplySeedDataAsync();

await app.ApplyNoticeRepairsAsync();

await app.ApplySessionWeekRepairAsync();

await app.RunAsync();

/// <summary>
/// Exposes the entry point to <c>WebApplicationFactory</c> in the integration tests.
/// Top-level statements compile into an internal Program; a partial declaration makes it public.
/// </summary>
public partial class Program;
