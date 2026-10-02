using System.Text;
using System.Threading.RateLimiting;
using Application.Authentication;
using Application.Services.Emails;
using Application.Services.Notifications;
using Application.Services.Reports;
using Application.Services.Storages;
using Infrastructure.Authentication;
using Infrastructure.Authorization;
using Infrastructure.Common;
using Infrastructure.Services.Emails;
using Infrastructure.Services.Notifications;
using Infrastructure.Services.Reports;
using Infrastructure.Services.Storages;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment
    )
    {
        services.AddCachingIntrenal();
        services.AddStoragesIntrenal();
        services.AddEmailIntrenal();
        services.AddNotificationsInternal();
        services.AddSecurityInternal();
        services.AddCorsInternal();
        services.AddRateLimiterInternal();
        services.AddAuthenticationInternal(configuration, environment);
        services.AddAuthorizationInternal();

        return services;
    }

    private static IServiceCollection AddCachingIntrenal(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddSignalR();

        return services;
    }

    private static IServiceCollection AddStoragesIntrenal(this IServiceCollection services)
    {
        services.AddScoped<IFileStorageService, LocalFileStorageService>();
        services.AddScoped<IExcelService, ExcelService>();
        services.AddScoped<IPdfService, PdfService>();
        services.AddScoped<IPdfService, PdfService>();

        return services;
    }

    private static IServiceCollection AddEmailIntrenal(this IServiceCollection services)
    {
        services
            .AddOptions<EmailSettingsOptions>()
            .BindConfiguration(EmailSettingsOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<IEmailService, MailKitEmailService>();

        return services;
    }

    private static IServiceCollection AddNotificationsInternal(this IServiceCollection services)
    {
        services.AddScoped<INotificationService, SignalRNotificationService>();

        return services;
    }

    private static IServiceCollection AddSecurityInternal(this IServiceCollection services)
    {
        services
            .AddOptions<JwtSettingsOptions>()
            .BindConfiguration(JwtSettingsOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<IUserContext, UserContext>();
        services.AddScoped<ITokenProvider, JwtTokenProvider>();
        services.AddScoped<IRequestFileProvider, HttpRequestFileProvider>();
        services.AddScoped<ICookieService, CookieService>();
        services.AddScoped(typeof(IPasswordHasher<>), typeof(PasswordHasher<>));

        return services;
    }

    private static IServiceCollection AddCorsInternal(this IServiceCollection services)
    {
        services.AddCors(options =>
        {
            options.AddPolicy(
                "AllowClientApp",
                policy =>
                {
                    policy
                        .WithOrigins([
                            "http://localhost:4200",
                            "https://new.ibtkar2025.com",
                            "https://ibtikar-competitions-api.miskit.net",
                        ])
                        .AllowAnyMethod()
                        .AllowAnyHeader()
                        .AllowCredentials();
                }
            );
        });

        return services;
    }

    private static IServiceCollection AddRateLimiterInternal(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0,
                    }
                )
            );

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        });

        return services;
    }

    private static IServiceCollection AddAuthenticationInternal(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment
    )
    {
        var jwtSettings =
            configuration.GetSection(JwtSettingsOptions.SectionName).Get<JwtSettingsOptions>()
            ?? throw new InvalidOperationException(
                $"Missing configuration section '{JwtSettingsOptions.SectionName}'."
            );

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.RequireHttpsMetadata = !environment.IsDevelopment();

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidAudience = jwtSettings.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtSettings.Secret)
                    ),
                    ClockSkew = TimeSpan.Zero, // no grace period — tokens expire exactly on time
                };

                options.Events = new JwtBearerEvents
                {
                    // 🔒 ONLY read token from cookie (plus query-string for SignalR hubs)
                    OnMessageReceived = context =>
                    {
                        // SignalR WebSockets cannot send Authorization headers or (cross-site in
                        // dev) cookies, so the client passes the JWT as ?access_token= on /hubs.
                        var accessToken = context.Request.Query["access_token"];
                        var isHubRequest = context.HttpContext.Request.Path.StartsWithSegments(
                            "/hubs"
                        );

                        if (isHubRequest && !string.IsNullOrEmpty(accessToken))
                        {
                            context.Token = accessToken;
                            return Task.CompletedTask;
                        }

                        // Remove the token from the request or it will read if you send it
                        context.Request.Headers.Remove("Authorization");

                        context.Token = context.Request.Cookies["access_token"];

                        return Task.CompletedTask;
                    },

                    OnChallenge = context =>
                    {
                        context.HandleResponse(); // stop default behavior
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return context.Response.WriteAsJsonAsync(
                            new { message = "unauthorized, please login" }
                        );
                    },

                    OnForbidden = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return context.Response.WriteAsJsonAsync(new { message = "forbidden" });
                    },
                };
            });

        return services;
    }

    private static IServiceCollection AddAuthorizationInternal(this IServiceCollection services)
    {
        services.AddAuthorization();
        services.AddScoped<PermissionProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddSingleton<
            IAuthorizationPolicyProvider,
            PermissionAuthorizationPolicyProvider
        >();

        return services;
    }
}
