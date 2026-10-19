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

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();

// After authentication on purpose: the global limiter partitions by user when it
// can see one, and an IP-only window throttles a whole campus behind one NAT.
app.UseAuthentication();

app.UseRateLimiter();

app.UseAuthorization();

app.UseApiDocs();

app.MapControllers();

app.MapHub<NotificationHub>("/hubs/notifications");

app.MapHealthChecks("/health");

await app.ApplyDatabaseAutoMigrationAsync();

await app.ApplySeedDataAsync();

await app.RunAsync();
