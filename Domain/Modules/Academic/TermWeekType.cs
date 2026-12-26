namespace Domain.Modules.Academic;

/// <summary>
/// What a week of the term is for. A teaching week counts toward the term's
/// teaching weeks — the denominator every absence figure is measured against;
/// the others are kept in the table and labelled so week numbering never shifts.
/// </summary>
public enum TermWeekType
{
    Teaching = 1,
    PracticalExam = 2,
    TheoryExam = 3,
    Holiday = 4,
    Review = 5,
}

public static class TermWeekTypes
{
    /// <summary>Only a plain teaching week counts toward the absence denominator.</summary>
    public static bool IsTeaching(this TermWeekType type) => type == TermWeekType.Teaching;
}
