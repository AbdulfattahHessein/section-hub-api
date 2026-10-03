using Api.Background;
using Api.Infrastructure;
using Api.OpenApi;
using Infrastructure.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi;
using System.Text.Json.Serialization;

namespace Api;

public static class DependencyInjection
{
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        services.AddControllers(options => options.ModelValidatorProviders.Clear());

        services.AddOpenApi().AddSwagger();

        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddProblemDetails();

        services.AddOptions();

        // services.AddHostedService<OutboxBackgroundWorker>();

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

    public static IServiceCollection AddSwagger(this IServiceCollection services)
    {
        services.AddSwaggerGen(options =>
        {
            options.CustomSchemaIds(id =>
                id.FullName?.Replace("Application.Features.", "").Replace('+', '-')
            );

            var securityScheme = new OpenApiSecurityScheme
            {
                Name = "JWT Authentication",
                Description = "Enter your JWT token in this field",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = JwtBearerDefaults.AuthenticationScheme,
                BearerFormat = "JWT",
            };

            options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, securityScheme);

            options.AddSecurityRequirement(document => new() { [new("bearer", document)] = [] });
        });

        return services;
    }

    private static IServiceCollection AddOpenApi(this IServiceCollection services)
    {
        return services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();

            options.AddSchemaTransformer<EnumSchemaTransformer>();

            options.CreateSchemaReferenceId = (json) =>
            {
                if (json.Type.FullName == null)
                    return json.Type.Name;

                return json.Type.FullName.Replace("Application.Features.", "");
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
