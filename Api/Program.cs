using Api;
using Api.Extensions;
using Application;
using Database;
using Infrastructure;
using Infrastructure.Services.Notifications;

var builder = WebApplication.CreateBuilder(args);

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

app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

app.UseApiDocs();

app.MapControllers();

app.MapHub<NotificationHub>("/hubs/notifications");

app.MapHealthChecks("/health");

await app.ApplyDatabaseAutoMigrationAsync();

await app.ApplySeedDataAsync();

await app.RunAsync();
