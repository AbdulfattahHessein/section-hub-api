using System.Text.Json;
using Application.Common.Deployment;
using Application.Database;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Database.Extensions;

/// <summary>
/// Wipes the demo data and lets the seeders rebuild it, on purpose and only on purpose. Two things
/// have to agree: the file <c>RESET-DEMO-DATA.flag</c> in the content root is the request, and
/// <c>Settings:AllowDemoReset</c> is the permission — false by default, and never enough in
/// Production. The file is deleted once the wipe has run, so a restart cannot repeat it, and a
/// backup of every table is written beside it first.
/// </summary>
/// <remarks>
/// Schema and migration history are left alone — only rows go — so the site comes back on the same
/// database with fresh seed data rather than on a database that has to be migrated from nothing.
/// </remarks>
public static class DemoDataResetExtensions
{
    public const string FlagFileName = "RESET-DEMO-DATA.flag";

    /// <summary>What the last reset did, written where the file manager can read it.</summary>
    public const string ResultFileName = "demo-reset-result.txt";

    public static Task<bool> ApplyDemoDataResetAsync(this IApplicationBuilder app) =>
        app.ApplyDemoDataResetAsync(force: false);

    /// <summary>
    /// The same wipe and reseed, without the flag file. Only for an admin asking on purpose:
    /// <paramref name="force"/> is what the one-shot admin endpoint passes, because the flag
    /// could not be delivered on the host. Returns false when there was nothing to do.
    /// </summary>
    public static async Task<bool> ApplyDemoDataResetAsync(
        this IApplicationBuilder app,
        bool force
    )
    {
        var environment = app.ApplicationServices.GetRequiredService<IHostEnvironment>();
        var configuration = app.ApplicationServices.GetRequiredService<IConfiguration>();
        var allowDemoReset =
            string.Equals(
                configuration[DemoResetDecision.AllowSettingKey],
                "true",
                StringComparison.OrdinalIgnoreCase
            );
        var startupLogger = app.ApplicationServices.GetRequiredService<ILogger<IAppDbContext>>();

        // The content root is where the app runs from; the web root is where the files were
        // uploaded to. Either one holding the flag means "do it".
        var candidates = new[] { environment.ContentRootPath, AppContext.BaseDirectory }
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => Path.Combine(path!, FlagFileName))
            .ToList();

        var flag = force ? null : candidates.FirstOrDefault(File.Exists);

        // A file on the host is a request, not a permission. Without the setting — and never in
        // Production, whatever the setting says — the file is left where it is and nothing is
        // deleted; the warning is the only trace, so it has to be loud.
        var decision = DemoResetDecision.Decide(
            allowSetting: allowDemoReset,
            flagPresent: force || flag is not null,
            isProduction: environment.IsProduction()
        );

        if (decision.ShouldWarn)
            startupLogger.LogWarning(
                "Demo reset refused ({Reason}): {Flag} is present at {Path}, AllowDemoReset={AllowDemoReset}, environment={Environment}. Nothing was deleted; remove the file if the request was a mistake.",
                decision.Reason,
                FlagFileName,
                flag ?? candidates[0],
                allowDemoReset,
                environment.EnvironmentName
            );

        if (!decision.Allowed)
            return false;

        var resultFile = Path.Combine(environment.ContentRootPath, ResultFileName);
        void Report(string line) =>
            File.AppendAllText(
                resultFile,
                $"{DateTimeOffset.UtcNow:O} {line}{Environment.NewLine}"
            );

        Report($"started; content root {environment.ContentRootPath}; flag {flag}");

        using var scope = app.ApplicationServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<IAppDbContext>>();

        // The model lives on the concrete context; the interface is what the rest of the app sees.
        var model = ((DbContext)db).Model;

        try
        {
            var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss");
            var backupDirectory = Path.Combine(environment.ContentRootPath, $"demo-backup-{stamp}");
            Directory.CreateDirectory(backupDirectory);

            var tables = model
                .GetEntityTypes()
                .Select(t => t.GetTableName())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct()
                .ToList();

            // Read every table through the connection rather than through EF: the model contains
            // owned and keyless types that have no set of their own, and a backup is a table
            // question, not an entity question.
            var connection = db.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync();

            var rows = 0;
            foreach (var table in tables)
            {
                var dump = new List<Dictionary<string, object?>>();

                await using var command = connection.CreateCommand();
                command.CommandText = $"SELECT * FROM [{table}]";

                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var row = new Dictionary<string, object?>(reader.FieldCount);
                    for (var i = 0; i < reader.FieldCount; i++)
                        row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    dump.Add(row);
                }

                rows += dump.Count;
                await File.WriteAllTextAsync(
                    Path.Combine(backupDirectory, $"{table.Replace('.', '_')}.json"),
                    JsonSerializer.Serialize(dump)
                );
            }

            foreach (var table in tables)
                await db.Database.ExecuteSqlRawAsync($"ALTER TABLE [{table}] NOCHECK CONSTRAINT ALL");

            foreach (var table in tables)
                await db.Database.ExecuteSqlRawAsync($"DELETE FROM [{table}]");

            foreach (var table in tables)
                await db.Database.ExecuteSqlRawAsync(
                    $"ALTER TABLE [{table}] WITH CHECK CHECK CONSTRAINT ALL"
                );

            // The wipe is only finished when the seeders have put the demo back: an empty site is
            // worse than the data it replaced, so the flag stays if nothing came back.
            await app.SeedDataAsync();

            // A demo should open on a feed that contains the warnings its own numbers promise:
            // the seed writes attendance rows directly, so nothing ever crossed a line in front
            // of the warning engine. One pass after the seed closes that gap.
            var warnings = await RecomputeWarningsAsync(app);

            var seeded = await db.Users.AsNoTracking().CountAsync();
            if (seeded == 0)
            {
                Report("wiped but nothing was seeded back; flag kept");
                logger.LogError(
                    "Demo data was wiped but the seeders put nothing back; the flag is still in place."
                );
                return false;
            }

            if (flag is not null)
                File.Delete(flag);

            Report(
                $"done; {rows} rows backed up to {backupDirectory}; {seeded} users seeded;"
                    + $" absence warnings {warnings};"
                    + " every record got a new id, so links and bookmarks saved before the reset"
                    + " no longer resolve, and saved UI settings go back to their defaults"
            );

            logger.LogWarning(
                "Demo data wiped on request: {Rows} rows backed up to {Directory}, deleted from {Tables} tables, and {Seeded} users seeded back.",
                rows,
                backupDirectory,
                tables.Count,
                seeded
            );

            return true;
        }
        catch (Exception ex)
        {
            // Leave the flag in place so the wipe can be retried, and do not start on half-deleted data.
            Report($"failed: {ex.GetType().Name}: {ex.Message}");
            logger.LogError(ex, "Demo data reset failed; the flag is still in place.");
            return false;
        }
    }

    /// <summary>
    /// Runs the absence-warning pass inside the reset's own scope and reports what it sent.
    /// A failure here must not undo the wipe: the demo is usable without a feed entry, and the
    /// flag has to be consumed so the site comes back up.
    /// </summary>
    private static async Task<string> RecomputeWarningsAsync(IApplicationBuilder app)
    {
        try
        {
            using var scope = app.ApplicationServices.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<MediatR.IMediator>();
            var result = await mediator.Send(
                new Application.Modules.Attendance.Warnings.RecomputeAbsenceWarnings.Command()
            );

            if (result.IsFailed)
                return "failed";

            var value = result.Value;
            return $"sent {value.WarningsSent} (denial {value.StudentsOverDenial},"
                + $" warning {value.StudentsOverWarning}, already {value.AlreadyWarned})";
        }
        catch (Exception ex)
        {
            return $"threw {ex.GetType().Name}";
        }
    }
}
