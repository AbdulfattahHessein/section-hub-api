using Application.Database;
using Database.Interceptors;
using EntityFramework.Exceptions.SqlServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Database;

public static class DependencyInjection
{
    public static IServiceCollection AddDatabase(
        this IServiceCollection services,
        IConfiguration configuration
    ) => services.AddSqlServer(configuration).AddHealthChecks(configuration);

    private static IServiceCollection AddSqlServer(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddSingleton<UpdateAuditableInterceptor>();

        // services.AddSingleton<SoftDeleteInterceptor>();

        // services.AddSingleton<AuditLoggingInterceptor>();

        // services.AddSingleton<DispatchDomainEventsInterceptor>();

        services.AddDbContext<IAppDbContext, AppDbContext>(
            (sp, options) =>
            {
                options
                    .UseSqlServer(configuration.GetConnectionString("DefaultConnection"))
                    .UseExceptionProcessor();

                options.AddInterceptors(
                    sp.GetRequiredService<UpdateAuditableInterceptor>()
                // sp.GetRequiredService<AuditLoggingInterceptor>(),
                // sp.GetRequiredService<DispatchDomainEventsInterceptor>()
                );
            }
        );

        return services;
    }

    private static IServiceCollection AddHealthChecks(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services
            .AddHealthChecks()
            .AddSqlServer(configuration.GetConnectionString("DefaultConnection")!);

        return services;
    }
}
