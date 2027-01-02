namespace Application.Common.Deployment;

/// <summary>
/// Whether a demo reset may run.
/// </summary>
/// <remarks>
/// Three things have to agree, and a production deployment is never one of them: the flag file is
/// how the request is made, the setting is how the owner allows it, and an environment that holds
/// real data refuses both. The rule lives here, apart from the wipe itself, so it can be stated
/// and tested without a database behind it.
/// </remarks>
public readonly record struct DemoResetDecision(bool Allowed, bool FlagIgnored, string Reason)
{
    /// <summary>
    /// The configuration key that allows the reset. Named here because the Database project
    /// reads configuration directly: it sits below Infrastructure, where the settings type lives.
    /// </summary>
    public const string AllowSettingKey = "Settings:AllowDemoReset";

    public const string AllowedReason = "allowed";
    public const string ProductionReason = "production";
    public const string DisabledReason = "disabled";
    public const string NoFlagReason = "no-flag";

    /// <summary>
    /// <paramref name="flagPresent"/> is the request; <paramref name="allowSetting"/> is the
    /// permission; <paramref name="isProduction"/> overrides both.
    /// </summary>
    public static DemoResetDecision Decide(
        bool allowSetting,
        bool flagPresent,
        bool isProduction
    )
    {
        // First, because it is the one answer a setting must never be able to change: a
        // production deployment that wipes itself is not a configuration, it is an outage.
        if (isProduction)
            return new DemoResetDecision(false, flagPresent, ProductionReason);

        if (!allowSetting)
            return new DemoResetDecision(false, flagPresent, DisabledReason);

        if (!flagPresent)
            return new DemoResetDecision(false, false, NoFlagReason);

        return new DemoResetDecision(true, false, AllowedReason);
    }

    /// <summary>
    /// Whether the refusal is worth a warning: a request that was made and not carried out. A
    /// start with no flag is the normal case and says nothing.
    /// </summary>
    public bool ShouldWarn => !Allowed && FlagIgnored;
}
