namespace Infrastructure.Common;

public sealed class SettingsOptions
{
    public const string SectionName = "Settings";

    public bool AutoMigration { get; init; }
    public bool SeedData { get; init; }
    public bool ApiDocs { get; init; }
}
