using System.Text.Json;
using Application.Database;
using Application.Modules.Attendance.Warnings;
using MediatR;

namespace Api.Background;

/// <summary>
/// Runs the weekly absence-warning pass: once, on Friday morning while a term is running.
/// </summary>
/// <remarks>
/// The pass itself is idempotent — a warning already standing at its level is not sent again — so
/// this runner only has to answer "is it time", and record that it ran. The record is a small file
/// beside the app, not a row: it has to survive a recycle of the app, and a file does that without
/// a schema change or a migration on a shared host. Two workers in one process cannot both win the
/// day: the write happens under a lock and the check is repeated inside it.
/// </remarks>
public sealed class AbsenceWarningRunner(
    IServiceScopeFactory scopeFactory,
    IHostEnvironment environment,
    ILogger<AbsenceWarningRunner> logger
)
{
    public const string MarkerFileName = "absence-warnings-run.json";

    private static readonly SemaphoreSlim Gate = new(1, 1);

    public sealed record Marker(
        string LastRunOn,
        DateTimeOffset LastRunAt,
        int WarningsSent,
        string Trigger
    );

    /// <summary>
    /// Runs the pass if it is due, or unconditionally when <paramref name="force"/> is set by the
    /// admin action. Returns what happened either way, so the caller can report it.
    /// </summary>
    public async Task<RunOutcome> RunAsync(bool force, string trigger, CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var marker = ReadMarker();
            var lastRunOn = DateOnly.TryParse(marker?.LastRunOn, out var parsed) ? parsed : (DateOnly?)null;

            using var scope = scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

            var today = DateOnly.FromDateTime(AbsenceWarningSchedule.ToLocal(now).DateTime);
            var termActive = await AbsenceWarningSchedule.TermActiveAsync(context, today, ct);

            if (!force && !AbsenceWarningSchedule.IsDue(now, lastRunOn, termActive))
            {
                return new RunOutcome(
                    Ran: false,
                    Reason: termActive ? "not due yet" : "no term is running",
                    Sent: 0,
                    AlreadyWarned: 0,
                    LastRunOn: lastRunOn,
                    NextRunAt: AbsenceWarningSchedule.NextRun(now),
                    TermActive: termActive
                );
            }

            var result = await mediator.Send(new RecomputeAbsenceWarnings.Command(), ct);
            if (result.IsFailed)
            {
                logger.LogWarning("Absence warning pass failed: {Error}", result.Error?.ToString());
                return new RunOutcome(false, "the pass failed", 0, 0, lastRunOn, AbsenceWarningSchedule.NextRun(now), termActive);
            }

            var value = result.Value;
            WriteMarker(
                new Marker(
                    today.ToString("yyyy-MM-dd"),
                    now,
                    value.WarningsSent,
                    trigger
                )
            );

            logger.LogInformation(
                "Absence warning pass ran ({Trigger}): {Sent} sent, {Already} already stood",
                trigger,
                value.WarningsSent,
                value.AlreadyWarned
            );

            return new RunOutcome(
                Ran: true,
                Reason: trigger,
                Sent: value.WarningsSent,
                AlreadyWarned: value.AlreadyWarned,
                LastRunOn: today,
                NextRunAt: AbsenceWarningSchedule.NextRun(now),
                TermActive: termActive,
                StudentsOverLine: value.StudentsOverLine,
                CoursesOverLine: value.CoursesOverLine,
                StudentsSent: value.StudentsSent,
                StudentsAlreadyWarned: value.StudentsAlreadyWarned
            );
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>
    /// The pass as the page reports it. Sent and AlreadyWarned count messages; the student fields
    /// are the ones a reader can act on, and they travel with the outcome so both the manual pass
    /// and the scheduled one can say the same sentence.
    /// </summary>
    public sealed record RunOutcome(
        bool Ran,
        string Reason,
        int Sent,
        int AlreadyWarned,
        DateOnly? LastRunOn,
        DateTimeOffset NextRunAt,
        bool TermActive,
        int StudentsOverLine = 0,
        int CoursesOverLine = 0,
        int StudentsSent = 0,
        int StudentsAlreadyWarned = 0
    );

    private string MarkerPath => Path.Combine(environment.ContentRootPath, MarkerFileName);

    public Marker? ReadMarker()
    {
        try
        {
            return File.Exists(MarkerPath)
                ? JsonSerializer.Deserialize<Marker>(File.ReadAllText(MarkerPath))
                : null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the absence-warning marker");
            return null;
        }
    }

    private void WriteMarker(Marker marker)
    {
        try
        {
            File.WriteAllText(MarkerPath, JsonSerializer.Serialize(marker));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not write the absence-warning marker");
        }
    }
}
