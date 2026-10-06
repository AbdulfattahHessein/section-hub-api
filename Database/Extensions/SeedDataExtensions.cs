using Application.Authentication;
using Application.Database;
using Database.Seeders;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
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
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordService>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        try
        {
            // await SeedAsync(dbContext, passwords, configuration);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while seeding the database.");
        }
    }

    internal static async Task SeedAsync(
        IAppDbContext context,
        IPasswordService passwords,
        IConfiguration configuration
    )
    {
        await RoleSeedData.SeedAsync(context);
        await PermissionSeedData.SeedAsync(context);
        await RolePermissionSeedData.SeedAsync(context);
        await AdminSeedData.SeedAsync(
            context,
            passwords,
            configuration["AdminSeed:Email"] ?? AdminSeedData.DefaultEmail,
            configuration["AdminSeed:Password"] ?? AdminSeedData.DefaultPassword
        );
        await DemoUsersSeedData.SeedAsync(context, passwords);
        await VenuesSeedData.SeedAsync(context);
        await AcademicSeedData.SeedAsync(context);
        await SectionsSeedData.SeedAsync(context);
        await CurriculumSeedData.SeedAsync(context);
        await GradingSeedData.SeedAsync(context);
        await SessionsSeedData.SeedAsync(context);
    }}
