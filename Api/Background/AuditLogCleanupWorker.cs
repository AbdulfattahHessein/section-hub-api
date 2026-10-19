using Infrastructure.Auditing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Api.Background;

/// <summary>
/// Daily sweep of the audit trail: rows older than six months are removed. It runs on its own
/// worker rather than sharing the outbox pump, because the two have nothing in common beyond
/// wanting a periodic pass.
/// </summary>
public sealed class AuditLogCleanupWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<AuditLogCleanupWorker> logger
) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(182); // ≈ six months

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Sleep before sweeping: on startup the worker would otherwise race the
                // migrations that create the very table it prunes.
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                using var scope = scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<AuditLogProcessor>();

                var deleted = await processor.CleanupAsync(Retention, stoppingToken);

                if (deleted > 0)
                    logger.LogInformation(
                        "Pruned {Count} audit rows older than {Days} days",
                        deleted,
                        (int)Retention.TotalDays
                    );
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Audit cleanup failure");
            }
        }
    }
}
