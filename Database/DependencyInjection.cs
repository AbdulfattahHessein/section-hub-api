using Application.Database;
using Database.Interceptors;
using EntityFramework.Exceptions.SqlServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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
                    .UseSqlServer(
                        configuration.GetConnectionString("DefaultConnection"),
                        // Queries with multiple collection includes fan out into
                        // huge cartesian joins; split them into one query per
                        // collection.
                        sql => sql.UseQuerySplittingBehavior(
                            QuerySplittingBehavior.SplitQuery
                        )
                    )
                    .UseExceptionProcessor()
                    // PendingModelChangesWarning defaults to Error in EF 9+ and the
                    // runtime-built model trips it even though design time reports
                    // the model in sync (`dotnet ef migrations has-pending-model-changes`
                    // -> "No changes"), which would block every startup auto-migration.
                    .ConfigureWarnings(w =>
                        w.Ignore(RelationalEventId.PendingModelChangesWarning)
                    );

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
