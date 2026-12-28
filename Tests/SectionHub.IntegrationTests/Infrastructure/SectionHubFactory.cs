using Application.Database;
using Application.Services.Emails;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net.Http.Json;
using Xunit;

namespace SectionHub.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the real API in-process (real pipeline, real MediatR handlers, real SQL Server)
/// against a throwaway database created for this run and dropped when the run ends.
/// </summary>
/// <remarks>
/// The connection string and the startup switches arrive as environment variables because
/// they are the last configuration source the API reads before appsettings.Local.json, so a
/// test run can never touch the developer's SectionHub database. Every run gets its own
/// database name; <see cref="EnsureStarted"/> refuses to continue if that did not take.
/// </remarks>
public sealed class SectionHubFactory : WebApplicationFactory<Program>
{
    /// <summary>
    /// Where the run gets its database. Unset: a throwaway database on the local SQL Server, created
    /// and dropped by the run. Set (SECTIONHUB_TEST_CONNECTION): that database is used as it is and
    /// never dropped, so a run can target a server the local machine does not host - and so the
    /// database survives the run and the suite stays runnable.
    /// </summary>
    private static readonly string? ExternalConnection = Environment.GetEnvironmentVariable(
        "SECTIONHUB_TEST_CONNECTION"
    );

    private readonly string _database =
        ExternalConnection is null
            ? $"SectionHub_IntegrationTests_{Guid.NewGuid():N}"
            : DatabaseNameOf(ExternalConnection);

    private static string DatabaseNameOf(string connection) =>
        connection
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2 && pair[0].Trim().Equals("Database", StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair[1].Trim())
            .FirstOrDefault()
        ?? throw new InvalidOperationException(
            "SECTIONHUB_TEST_CONNECTION has no Database= entry: " + connection
        );

    public const string AdminEmail = "admin@sectionhub.local";
    public const string AdminPassword = "Admin@123456";
    public const string TAEmail = "ta@sectionhub.local";
    public const string DemoPassword = "Test@123456";

    public SectionHubFactory()
    {
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection",
            ExternalConnection
                ?? $"Server=.;Database={_database};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;Pooling=False"
        );
        Environment.SetEnvironmentVariable("Settings__AutoMigration", "true");
        Environment.SetEnvironmentVariable("Settings__SeedData", "true");

        EnsureStarted();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development: no HTTPS redirect and no rate limiter (see Program.cs), which is
        // what a test client wants; everything else is the production code path.
        builder.UseEnvironment("Development");

        builder.ConfigureTestServices(services =>
        {
            // SMTP is replaced at the seam: the channel under test is the staging and the
            // after-commit flush, not MailKit. Everything else is the real wiring.
            services.RemoveAll<IEmailService>();
            services.AddSingleton<RecordingEmailService>();
            services.AddSingleton<IEmailService>(sp =>
                sp.GetRequiredService<RecordingEmailService>()
            );
        });
    }

    /// <summary>The emails the notification channel would have sent.</summary>
    public RecordingEmailService Emails => Services.GetRequiredService<RecordingEmailService>();

    /// <summary>
    /// Touching <see cref="WebApplicationFactory{TEntryPoint}.Services"/> starts the host, which
    /// applies the migrations and the demo seed. This also proves the run is pointed at the
    /// throwaway database before a single test executes.
    /// </summary>
    private void EnsureStarted()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var connection = db.Database.GetConnectionString() ?? string.Empty;

        if (!connection.Contains(_database, StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Integration tests resolved the wrong database connection: " + connection
            );
    }

    /// <summary>Runs a block against a fresh scoped <see cref="IAppDbContext"/>.</summary>
    public async Task<T> DbAsync<T>(Func<IAppDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<IAppDbContext>());
    }

    /// <summary>A client whose cookie jar already holds a signed-in session.</summary>
    public async Task<HttpClient> LoginAsync(string email = AdminEmail, string? password = null)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = password ?? (email == AdminEmail ? AdminPassword : DemoPassword) }
        );

        response.EnsureSuccessStatusCode();
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        // Only a database this run created is dropped: an external one belongs to whoever
        // pointed the run at it and must still be there for the next run.
        if (disposing && ExternalConnection is null)
        {
            try
            {
                using var scope = Services.CreateScope();
                scope
                    .ServiceProvider.GetRequiredService<IAppDbContext>()
                    .Database.EnsureDeleted();
            }
            catch
            {
                // The run is over; a leftover throwaway database is harmless.
            }
        }

        base.Dispose(disposing);
    }
}

/// <summary>One fixture for the whole run: the database is shared, the tests are not parallel.</summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<SectionHubFactory>
{
    public const string Name = "integration";
}
