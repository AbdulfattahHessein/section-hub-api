using Api;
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

app.UseStaticFiles();

// After authentication on purpose: the global limiter partitions by user when it
// can see one, and an IP-only window throttles a whole campus behind one NAT.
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

app.MapFallbackToFile("index.html");

app.MapHub<NotificationHub>("/hubs/notifications");

app.MapHealthChecks("/health");

await app.ApplyDatabaseAutoMigrationAsync();

await app.ApplySeedDataAsync();

await app.RunAsync();

/// <summary>
/// Exposes the entry point to <c>WebApplicationFactory</c> in the integration tests.
/// Top-level statements compile into an internal Program; a partial declaration makes it public.
/// </summary>
public partial class Program;
