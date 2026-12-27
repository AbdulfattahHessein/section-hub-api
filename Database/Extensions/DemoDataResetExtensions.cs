using System.Collections;
using System.Text.Json;
using Application.Database;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Database.Extensions;

/// <summary>
/// Wipes the demo data and lets the seeders rebuild it, on purpose and only on purpose: the file
/// <c>RESET-DEMO-DATA.flag</c> in the content root is the switch. The file is deleted once the wipe
/// has run, so a restart cannot repeat it, and a backup of every table is written beside it first.
/// </summary>
/// <remarks>
/// Schema and migration history are left alone — only rows go — so the site comes back on the same
/// database with fresh seed data rather than on a database that has to be migrated from nothing.
/// </remarks>
public static class DemoDataResetExtensions
{
    public const string FlagFileName = "RESET-DEMO-DATA.flag";

    public static async Task ApplyDemoDataResetAsync(this IApplicationBuilder app)
    {
        var environment = app.ApplicationServices.GetRequiredService<IHostEnvironment>();
        var flag = Path.Combine(environment.ContentRootPath, FlagFileName);

        if (!File.Exists(flag)) return;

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

            var rows = 0;
            foreach (var entityType in model.GetEntityTypes())
            {
                var clrType = entityType.ClrType;
                var set = (IQueryable)
                    typeof(IAppDbContext)
                        .GetMethod(nameof(IAppDbContext.Set))!
                        .MakeGenericMethod(clrType)
                        .Invoke(db, null)!;

                var data = set.Cast<object>().ToList();
                rows += data.Count;

                var file = Path.Combine(backupDirectory, $"{clrType.Name}.json");
                await File.WriteAllTextAsync(
                    file,
                    JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = false })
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

            File.Delete(flag);

            logger.LogWarning(
                "Demo data wiped on request: {Rows} rows backed up to {Directory}, then deleted from {Tables} tables. Seeders rebuild next.",
                rows,
                backupDirectory,
                tables.Count
            );
        }
        catch (Exception ex)
        {
            // Leave the flag in place so the wipe can be retried, and do not start on half-deleted data.
            logger.LogError(ex, "Demo data reset failed; the flag is still in place.");
        }
    }
}
