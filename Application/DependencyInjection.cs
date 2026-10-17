using System.Globalization;
using Application.Common.CQRS.Behaviors;
using Application.Database;
using Application.Features.Notifications;
using Application.Features.Notifications.Outbox;
using Application.Services.Notifications;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("ar");

        var applicationAssembly = typeof(IAppDbContext).Assembly;

        services.AddValidatorsFromAssembly(applicationAssembly);

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(ArchivedYearGuardBehavior<,>));
        });

        services.AddScoped<INotificationDispatcher, NotificationDispatcher>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddScoped<OutboxProcessor>();

        return services;
    }
}
