using System.Globalization;
using Application.Common.CQRS.Behaviors;
using Application.Common.Outbox;
using Application.Database;
using Application.Modules.Notifications;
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

        // The in-system channel stages its SignalR pushes in NotificationPushes and the outbox
        // pump flushes them once its batch is committed. Both registrations have to resolve to
        // the same scoped instance, so the interface is a factory over the concrete type —
        // registering the type twice would give the handler and the pump separate queues.
        services.AddScoped<NotificationPushes>();
        services.AddScoped<IOutboxAfterCommit>(provider =>
            provider.GetRequiredService<NotificationPushes>()
        );

        // The email channel stages beside the push queue and flushes after the same commit.
        services.AddScoped<EmailPushes>();
        services.AddScoped<IOutboxAfterCommit>(provider => provider.GetRequiredService<EmailPushes>());

        return services;
    }
}
