namespace Application.Modules.Swaps.Common;

/// <summary>
/// Tunables of the swap workflow. The defaults are the product decision; a
/// deployment may override them from the "SwapSettings" configuration section.
/// </summary>
public sealed record SwapSettings
{
    /// <summary>Largest ring the matcher may propose (a direct swap is 2).</summary>
    public int MaxCycleLength { get; init; } = 5;

    /// <summary>How long students have to confirm a proposal.</summary>
    public int StudentConfirmHours { get; init; } = 48;

    /// <summary>How long an administrator has to decide after everyone confirmed.</summary>
    public int AdminApprovalHours { get; init; } = 72;

    /// <summary>How long a pending request stays eligible for matching.</summary>
    public int RequestLifetimeDays { get; init; } = 14;
}
