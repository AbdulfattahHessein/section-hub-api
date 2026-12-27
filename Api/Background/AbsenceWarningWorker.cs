using Application.Modules.Attendance.Warnings;

namespace Api.Background;

/// <summary>
/// Asks the warning runner whether it is time, every quarter of an hour.
/// </summary>
/// <remarks>
/// A short poll rather than a timer aimed at Friday 07:00: the host recycles the app whenever it
/// likes, and a timer set for one instant would be lost with it. Asking repeatedly is cheap — the
/// runner answers from a file and a term lookup — and it means a recycle at 06:59 still runs the
/// pass at 07:00, while a recycle at 07:05 finds the day already recorded and does nothing.
/// </remarks>
public sealed class AbsenceWarningWorker(
    AbsenceWarningRunner runner,
    ILogger<AbsenceWarningWorker> logger
) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // A first check shortly after boot, so a restart across the run hour still catches it.
        await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await runner.RunAsync(force: false, trigger: "schedule", stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Absence warning worker failed");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }
}
