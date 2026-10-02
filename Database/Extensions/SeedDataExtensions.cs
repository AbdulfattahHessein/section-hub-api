using Application.Database;
using Database.Seeders;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Database.Extensions;

public static class SeedDataExtensions
{
    public static async Task SeedDataAsync(this IApplicationBuilder app)
    {
        using var scope = app.ApplicationServices.CreateAsyncScope();

        var logger = scope.ServiceProvider.GetRequiredService<ILogger<IAppDbContext>>();

        var dbContext = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        try
        {
            await SeedAsync(dbContext);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while seeding the database.");
        }
    }

    internal static async Task SeedAsync(IAppDbContext context)
    {
        await DepartmentSeedData.SeedAsync(context);
    }
}
