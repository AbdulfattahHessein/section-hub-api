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

            app.UseSwaggerWithUi();
        }

        private void UseScalarApi()
        {
            app.MapOpenApi();

            app.MapGet("/", () => Results.Redirect("/scalar"))
                .ExcludeFromDescription()
                .ExcludeFromApiReference();

            app.MapScalarApiReference(options =>
            {
                options.AddPreferredSecuritySchemes("Bearer");

                options
                    .WithTitle("My API")
                    .WithTheme(ScalarTheme.BluePlanet)
                    .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient);
            });
        }

        private void UseSwaggerWithUi()
        {
            app.UseSwagger()
                .UseSwaggerUI(options =>
                {
                    // Enables the "Try it out" mode for all endpoints by default
                    options.EnableTryItOutByDefault();
                });
        }
    }
}
