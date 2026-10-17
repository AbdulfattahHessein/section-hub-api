using Application.Features.Notifications.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Api.Background;

/// <summary>
/// Poll-based outbox pump: 20-message batches, 10s idle / 2s busy cadence, and
/// a daily cleanup (30d processed / 90d dead). Registered in
/// Api/DependencyInjection.cs; it stays silent while the queue is empty.
/// </summary>
public sealed class OutboxBackgroundWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxBackgroundWorker> logger
) : BackgroundService
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan BusyDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromDays(1);
    private static readonly TimeSpan ProcessedRetention = TimeSpan.FromDays(30);
    private static readonly TimeSpan DeadRetention = TimeSpan.FromDays(90);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var lastCleanup = DateTimeOffset.UtcNow;

        while (!stoppingToken.IsCancellationRequested)
        {
            var processed = 0;
            try
            {
                using var scope = scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<OutboxProcessor>();

                processed = await processor.ProcessPendingAsync(stoppingToken);

                if (DateTimeOffset.UtcNow - lastCleanup >= CleanupInterval)
                {
                    await processor.CleanupAsync(ProcessedRetention, DeadRetention, stoppingToken);
                    lastCleanup = DateTimeOffset.UtcNow;
                }
            }
            catch (OperationCanceledException)
            {
                // Shutdown — nothing to report.
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Outbox worker failure");
            }

            // A full batch hints that more messages may be pending — poll faster.
            var delay = processed >= OutboxProcessor.BatchSize ? BusyDelay : IdleDelay;
            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
