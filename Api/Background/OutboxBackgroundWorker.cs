using Application.Common.Outbox;
using Infrastructure.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Api.Background;

/// <summary>
/// Poll-based outbox pump: 20-message batches, 10s idle / 2s busy cadence, and
/// a daily cleanup (30d processed / 90d dead). Registered in
/// Api/DependencyInjection.cs; it stays silent while the queue is empty.
/// </summary>
/// <remarks>
/// The cadence is a backstop, not the delivery path: a writer that commits a message rings
/// <see cref="IOutboxSignal"/>, which cuts the sleep short, so an idle system still delivers
/// promptly while an empty queue costs one query per idle interval.
/// </remarks>
public sealed class OutboxBackgroundWorker(
    IServiceScopeFactory scopeFactory,
    IOutboxSignal signal,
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

            // A full batch hints that more messages may be pending — poll faster. Either way we
            // wait on the doorbell, so a commit made in this window wakes us immediately.
            var delay = processed >= OutboxProcessor.BatchSize ? BusyDelay : IdleDelay;
            try
            {
                await signal.WaitAsync(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
