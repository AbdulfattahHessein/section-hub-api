using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Application.Authentication;
using Application.Common.Attendance;
using Application.Common.Outbox;
using Application.Modules.Swaps.Common;
using Application.Services.Emails;
using Application.Services.Notifications;
using Application.Services.Reports;
using Application.Services.Storages;
using Infrastructure.Auditing;
using Infrastructure.Authentication;
using Infrastructure.Authorization;
using Infrastructure.Common;
using Infrastructure.Outbox;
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
using Microsoft.EntityFrameworkCore;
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
        // The swap limits: defaults live in the Application record, a deployment may
        // override any of them from configuration.
        services.AddSingleton(
            configuration.GetSection("SwapSettings").Get<SwapSettings>() ?? new SwapSettings()
        );

        // Same for the absence thresholds.
        services.AddSingleton(
            configuration.GetSection("AttendanceSettings").Get<AttendanceSettings>()
                ?? new AttendanceSettings()
        );

        services.AddCachingIntrenal();
        services.AddStoragesIntrenal();
        services.AddEmailIntrenal();
        services.AddNotificationsInternal();
        services.AddOutboxInternal();
        services.AddAuditingInternal();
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

    /// <summary>
    /// The transactional outbox: a port in Application, the durable queue and its pump here.
    /// The queue lives in the Database project; this is what hands it out.
    /// </summary>
    private static IServiceCollection AddOutboxInternal(this IServiceCollection services)
    {
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddScoped<OutboxProcessor>();

        // Singleton: the pump waits on it and every request scope pulses it, so the doorbell
        // has to be the same object on both sides.
        services.AddSingleton<IOutboxSignal, OutboxSignal>();

        return services;
    }

    private static IServiceCollection AddAuditingInternal(this IServiceCollection services)
    {
        services.AddScoped<AuditLogProcessor>();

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
        services.AddScoped<IPasswordService, PasswordService>();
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
                            "http://localhost:4300",
                            // The Capacitor wrapper: the WebView's own origin on Android
                            // (https://localhost) and iOS (capacitor://localhost).
                            "https://localhost",
                            "capacitor://localhost",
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
        // Account-keyed throttle for the login endpoint (see LoginAttemptLimiter).
        services.AddSingleton<Security.LoginAttemptLimiter>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Second line for credential endpoints: a loose per-IP ceiling on top of
            // the global limiter. It used to be 5/min/IP, which locked every user in a
            // faculty building out for a minute after five wrong passwords from anyone
            // behind the same NAT. The real per-account throttle now lives in
            // LoginAttemptLimiter; this one only slows a password spray from one host.
            options.AddPolicy(
                "login",
                context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 30,
                            Window = TimeSpan.FromMinutes(1),
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                            QueueLimit = 0,
                        }
                    )
            );

            // The same envelope every other failure uses: a sentence the screen can show as it
            // is, and a code so the client can tell a throttle from a broken request.
            options.OnRejected = (context, ct) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                return new ValueTask(
                    context.HttpContext.Response.WriteAsJsonAsync(
                        new
                        {
                            message = "الطلبات كثيرة جدًا — استنى لحظة وجرّب تاني.",
                            code = "RateLimit.Exceeded",
                        },
                        ct
                    )
                );
            };

            // Health probes and the notification hub must never be throttled by the
            // global window: probes poll, and the hub keeps a long-lived connection
            // per client whose negotiate handshake was being rejected mid-session —
            // the app stayed usable but silently stopped receiving pushes.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var path = context.Request.Path;

                if (path == "/health" || path.StartsWithSegments("/hubs"))
                    return RateLimitPartition.GetNoLimiter("unthrottled");

                // Only the API is throttled. The shell, the bundle and the lazy chunks are what
                // the browser needs to draw a page: counting them meant a reload during fast
                // navigation was answered with this limiter's JSON instead of the application,
                // and the browser showed the sentence as plain text on a white page.
                if (!path.StartsWithSegments("/api"))
                    return RateLimitPartition.GetNoLimiter("not-api");

                // Reading is cheap and constant — a single screen makes a dozen calls, and a
                // person clicking through the app can pass a hundred a minute without trying.
                // Writing is the half worth a tighter ceiling: it is what changes data.
                var isRead =
                    HttpMethods.IsGet(context.Request.Method)
                    || HttpMethods.IsHead(context.Request.Method)
                    || HttpMethods.IsOptions(context.Request.Method);

                // Partition per signed-in user once we know who it is. An IP window
                // is the wrong unit here: a campus puts every user behind one NAT
                // address, so one busy screen consumed the budget for everyone and
                // the app logged real sessions out mid-use. Anonymous traffic (and
                // everything that arrives before authentication) still goes by IP.
                var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);

                var who = userId is null
                    ? $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}"
                    : $"user:{userId}";

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: $"{who}:{(isRead ? "read" : "write")}",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = isRead ? 600 : 100,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0,
                    }
                );
            });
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
                    // 🔒 ONLY read token from cookie
                    OnMessageReceived = context =>
                    {
                        // Remove the token from the request or it will read if you send it
                        context.Request.Headers.Remove("Authorization");

                        context.Token = context.Request.Cookies["access_token"];

                        return Task.CompletedTask;
                    },

                    // A token is only as good as the account it names: a deactivated user,
                    // or one whose password changed after it was issued, loses the session
                    // even though the token itself is still signed and unexpired.
                    // Deliberately uncached (unlike permissions): TokenRevocationTests
                    // pins revocation to the very next request, so this stays one
                    // primary-key lookup per authenticated request.
                    OnTokenValidated = async context =>
                    {
                        var services = context.HttpContext.RequestServices;
                        var db = services.GetRequiredService<Application.Database.IAppDbContext>();

                        var userIdClaim = context.Principal?.FindFirstValue(
                            ClaimTypes.NameIdentifier
                        );
                        var versionClaim = context.Principal?.FindFirstValue(
                            JwtTokenProvider.TokenVersionClaim
                        );

                        if (
                            !Guid.TryParse(userIdClaim, out var userId)
                            || !int.TryParse(versionClaim, out var version)
                        )
                        {
                            context.Fail("token is missing its account claims");
                            return;
                        }

                        var account = await db
                            .Users.Where(u => u.Id == userId)
                            .Select(u => new { u.TokenVersion, u.IsActive })
                            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

                        if (account is null || !account.IsActive)
                            context.Fail("account is not active");
                        else if (account.TokenVersion != version)
                            context.Fail("credentials changed after this token was issued");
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
        services.AddAuthorization(options =>
        {
            // The student's own surface (/api/me/*) is guarded by who is calling, not by what
            // they hold: see StudentOnly for why a permission cannot answer that question.
            options.AddPolicy(
                StudentOnly.PolicyName,
                policy =>
                    policy
                        .RequireAuthenticatedUser()
                        .AddRequirements(new StudentOnlyRequirement())
            );
        });
        services.AddScoped<PermissionProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, StudentOnlyHandler>();
        services.AddSingleton<
            IAuthorizationPolicyProvider,
            PermissionAuthorizationPolicyProvider
        >();

        return services;
    }
}
