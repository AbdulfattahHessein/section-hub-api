using Application.Modules.Swaps.Matching;

namespace Api.Background;

/// <summary>
/// Runs the swap brain every couple of minutes: expire what lapsed, then match what
/// is waiting. It lives outside the request pipeline so creating a request returns
/// immediately and a slow match never delays a student.
/// </summary>
public sealed class SwapCycleWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<SwapCycleWorker> logger
) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var runner = scope.ServiceProvider.GetRequiredService<SwapCycleRunner>();
                await runner.RunAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Swap cycle failed");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }
}
