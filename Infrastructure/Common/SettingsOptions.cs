namespace Infrastructure.Common;

public sealed class SettingsOptions
{
    public const string SectionName = "Settings";

    public bool AutoMigration { get; init; }
    public bool SeedData { get; init; }
    public bool ApiDocs { get; init; }

    /// <summary>
    /// Whether the demo reset may run at all. False by default, and ignored in Production: the
    /// flag file alone used to be enough to wipe every table and reseed the demo on top.
    /// </summary>
    public bool AllowDemoReset { get; init; }
}
