namespace Application.Common.Grading;

/// <summary>
/// The year-work score rule: the raw total is the sum of assessment grades plus
/// bonus points, clamped to the offering's year-work maximum
/// (e.g. 19 + 3 = 22, clamped to 20). Single source of truth for the gradebook,
/// the transcript and the student profile so the three views can never disagree.
/// </summary>
public readonly record struct YearWorkScore(decimal Earned, decimal Bonus, decimal Max)
{
    /// <summary>Unclamped total: assessment grades + bonus points.</summary>
    public decimal Raw => Earned + Bonus;

    /// <summary>Total after clamping to <see cref="Max"/>.</summary>
    public decimal Capped => Math.Min(Raw, Max);

    /// <summary>True when the raw total exceeded the offering maximum.</summary>
    public bool IsCapped => Raw > Max;
}
