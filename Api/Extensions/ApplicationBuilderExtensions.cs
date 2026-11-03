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

        public void UseApiDocs()
        {
            if (!app.Settings.ApiDocs)
                return;

            app.UseScalarApi();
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
