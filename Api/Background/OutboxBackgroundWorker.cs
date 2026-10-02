using Application.Features.Notifications.Outbox;

namespace Api.Background;

public sealed class OutboxBackgroundWorker(
    IServiceScopeFactory scopes,
    ILogger<OutboxBackgroundWorker> logger
) : BackgroundService
{
    private const int BatchSize = 20;
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan BusyDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(24);
    private static readonly TimeSpan ProcessedRetention = TimeSpan.FromDays(30);
    private static readonly TimeSpan DeadRetention = TimeSpan.FromDays(90);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var lastCleanup = DateTimeOffset.UtcNow;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<OutboxProcessor>();
                var processed = await processor.ProcessBatchAsync(BatchSize, stoppingToken);

                lastCleanup = await CleanupIfDueAsync(processor, lastCleanup, stoppingToken);

                await Task.Delay(processed == 0 ? IdleDelay : BusyDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception ex)
            {
                logger.LogError(ex, "Outbox worker iteration failed");
                await Task.Delay(IdleDelay, stoppingToken);
            }
        }
    }

    private async Task<DateTimeOffset> CleanupIfDueAsync(
        OutboxProcessor processor,
        DateTimeOffset lastCleanup,
        CancellationToken ct
    )
    {
        if (DateTimeOffset.UtcNow - lastCleanup < CleanupInterval)
            return lastCleanup;

        var deleted = await processor.CleanupAsync(ProcessedRetention, DeadRetention, ct);

        if (deleted > 0)
            logger.LogInformation("Outbox cleanup deleted {DeletedCount} old messages", deleted);

        return DateTimeOffset.UtcNow;
    }
}
