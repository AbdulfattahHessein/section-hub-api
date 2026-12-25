namespace Application.Modules.Grading.GradeChanges;

/// <summary>
/// Puts the writer's reason on the audit row a grade change just produced, and reads the value
/// a grade had before a given change. Implemented where the audit trail lives.
/// </summary>
public interface IGradeChangeWriter
{
    /// <summary>Attaches the reason to the newest audit row for this grade record.</summary>
    Task AttachReasonAsync(Guid gradeRecordId, string reason, CancellationToken ct = default);

    /// <summary>
    /// The score this record had before its most recent change, or null when there is no
    /// earlier value to go back to (the record was created, not edited).
    /// </summary>
    Task<decimal?> PreviousScoreAsync(Guid gradeRecordId, CancellationToken ct = default);
}
