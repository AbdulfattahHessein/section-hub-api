using System.Text.Json.Serialization;
using Api.Background;
using Api.Infrastructure;
using Api.OpenApi;
using Infrastructure.Common;
using Microsoft.AspNetCore.ResponseCompression;

namespace Api;

public static class DependencyInjection
{
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        services.AddControllers(options => options.ModelValidatorProviders.Clear());

        services.AddOpenApi();

        // Compress JSON payloads (brotli first, gzip fallback). Static files are
        // served as-is so only dynamic responses take the compression path.
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat([
                "application/problem+json",
            ]);
        });

        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddProblemDetails();

        services.AddOptions();

        // Consumes the outbox queue: retries failed messages and prunes old
        // rows (30d processed / 90d dead). Empty tables cost a single indexed
        // query every 10s. A message committed by a request wakes the pump early.
        services.AddHostedService<OutboxBackgroundWorker>();

        // Prunes the audit trail daily (six-month retention).
        services.AddHostedService<AuditLogCleanupWorker>();

        // Expires and matches section swap requests outside the request pipeline.
        services.AddHostedService<SwapCycleWorker>();

        // Sends the weekly absence warnings on Friday morning while a term is running. The runner
        // is registered too: the admin action calls it directly so a run can be proved on demand.
        services.AddSingleton<AbsenceWarningRunner>();
        services.AddHostedService<AbsenceWarningWorker>();

        services.ConfigureHttpJsonOptions(options =>
        {
            // This makes enums appear as strings in the OpenAPI spec and Scalar UI
            // options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());

            // This code is for CurrentDepth (64) is equal to or larger than the maximum allowed depth of 64.
            // This error appear when comment these 3 lines of code => "Cannot write the next JSON object or array"
            options.SerializerOptions.MaxDepth = 256;
            options.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
            options.SerializerOptions.WriteIndented = false;
        });

        return services;
    }

    public static IServiceCollection AddOpenApi(this IServiceCollection services)
    {
        return services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();

            options.AddSchemaTransformer<EnumSchemaTransformer>();

            options.CreateSchemaReferenceId = (json) =>
            {
                if (json.Type.FullName == null)
                    return json.Type.Name;

                return json.Type.FullName.Replace("Application.Modules.", "");
            };
        });
    }

    private static IServiceCollection AddOptions(this IServiceCollection services)
    {
        services
            .AddOptions<SettingsOptions>()
            .BindConfiguration(SettingsOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }
}
