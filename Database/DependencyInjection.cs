using Application.Database;
using Application.Modules.Grading.GradeChanges;
using Database.Auditing;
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
        services.AddScoped<IGradeChangeLog, GradeChangeLog>();
        services.AddScoped<IGradeChangeWriter, GradeChangeWriter>();

        services.AddSingleton<UpdateAuditableInterceptor>();
        services.AddSingleton<AuditLoggingInterceptor>();
        services.AddSingleton<OutboxSignalInterceptor>();

        // Pooled: contexts are rented per request instead of allocated fresh, which
        // removes the DbContext construction cost from every request's hot path.
        // The interceptors are singletons, so nothing request-scoped is captured.
        services.AddDbContextPool<IAppDbContext, AppDbContext>(
            (sp, options) =>
            {
                options
                    .UseSqlServer(
                        configuration.GetConnectionString("DefaultConnection"),
                        // Queries with multiple collection includes fan out into
                        // huge cartesian joins; split them into one query per
                        // collection.
                        sql => sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)
                    )
                    .UseExceptionProcessor();

                options.AddInterceptors(
                    sp.GetRequiredService<UpdateAuditableInterceptor>(),
                    sp.GetRequiredService<AuditLoggingInterceptor>(),
                    sp.GetRequiredService<OutboxSignalInterceptor>()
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
