using Database.Extensions;
using Infrastructure.Common;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;

namespace Api.Extensions;

public static class ApplicationBuilderExtensions
{
    extension(WebApplication app)
    {
        private SettingsOptions Settings =>
            app.Services.GetRequiredService<IOptions<SettingsOptions>>().Value;

        public async Task ApplySeedDataAsync()
        {
            if (app.Settings.SeedData)
                await app.SeedDataAsync();
        }

        public async Task ApplyDatabaseAutoMigrationAsync()
        {
            if (app.Settings.AutoMigration)
                await app.ApplyMigrationsAsync();
        }

        /// <summary>
        /// One-time data repairs that belong with the schema but cannot be written as SQL: the
        /// attendance notices sent under the old denominator, rewritten from each student's own
        /// record. Idempotent — a repaired row no longer matches what it looks for.
        /// </summary>
        /// <summary>
        /// The demo wipe, when the flag file is there. Runs before the seeders so they rebuild on
        /// empty tables, and after migrations so the schema is the one being filled.
        /// </summary>
        public async Task ApplyDemoDataResetAsync()
        {
            // Not behind the seed switch: the flag is the permission, and the reset seeds what it
            // wiped itself so a deployment without seeding cannot leave an empty site.
            await DemoDataResetExtensions.ApplyDemoDataResetAsync(app);
        }

        public async Task ApplySessionWeekRepairAsync()
        {
            await SessionWeekRepairExtensions.ApplySessionWeekRepairAsync(app);
        }

        public async Task ApplyNoticeRepairsAsync()
        {
            if (app.Settings.AutoMigration)
                await AttendanceNoticeRepairExtensions.ApplyAttendanceNoticeRepairAsync(app);
        }

        public void UseApiDocs()
        {
            if (!app.Settings.ApiDocs)
                return;

            app.UseScalarApi();
        }

        /// <summary>
        /// Baseline response hardening. The API also serves the SPA, so the CSP has to
        /// allow the app itself: same-origin scripts and connections, inline styles
        /// (Angular/Tailwind write them), the two Google font hosts, and the SignalR
        /// sockets. Inline scripts stay allowed because index.html boots the theme
        /// before first paint; everything else is locked down.
        /// </summary>
        public void UseSecurityHeaders()
        {
            app.Use(
                async (context, next) =>
                {
                    var headers = context.Response.Headers;

                    headers["X-Content-Type-Options"] = "nosniff";
                    headers["X-Frame-Options"] = "DENY";
                    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                    headers["Content-Security-Policy"] =
                        "default-src 'self'; "
                        + "script-src 'self' 'unsafe-inline'; "
                        + "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; "
                        + "font-src 'self' https://fonts.gstatic.com data:; "
                        + "img-src 'self' data:; "
                        + "connect-src 'self' ws: wss:; "
                        + "object-src 'none'; "
                        + "base-uri 'self'; "
                        + "form-action 'self'; "
                        + "frame-ancestors 'none'";

                    // Only meaningful over TLS (production); a browser ignores it on http.
                    if (context.Request.IsHttps)
                        headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";

                    await next();
                }
            );
        }

        private void UseScalarApi()
        {
            app.MapOpenApi();

            if (app.Environment.IsDevelopment())
            {
                app.MapGet("/", () => Results.Redirect("/scalar"))
                    .ExcludeFromDescription()
                    .ExcludeFromApiReference();
            }

            app.MapScalarApiReference(options =>
            {
                options.AddPreferredSecuritySchemes("Bearer");

                options
                    .WithTitle("My API")
                    .WithTheme(ScalarTheme.BluePlanet)
                    .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient);
            });
        }
    }
}
