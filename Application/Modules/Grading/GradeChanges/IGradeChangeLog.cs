namespace Application.Modules.Grading.GradeChanges;

/// <summary>
/// One recorded change to a student's grade, already resolved to the names a reader needs:
/// who the student is, which item the score belongs to, and who made the change. The audit
/// rows themselves hold ids and raw JSON, which is no use to anyone reading the history.
/// </summary>
public sealed record GradeChangeRow(
    DateTimeOffset At,
    Guid GradeRecordId,
    string StudentName,
    string? UniversityCode,
    string ItemTitle,
    decimal? OldScore,
    decimal? NewScore,
    string ChangedBy,
    string Action,
    string? Reason
);

public sealed record GradeChangePage(
    IReadOnlyList<GradeChangeRow> Rows,
    int Total,
    int Page,
    int PageSize,
    IReadOnlyList<GradeChangeActor> Actors
);

/// <summary>Someone who appears in the history, so the reader can filter down to them.</summary>
public sealed record GradeChangeActor(Guid Id, string Name);

/// <summary>
/// Reads the grade rows out of the write-audit trail. Implemented where the trail lives, so
/// the application layer can ask for a page of history without knowing its storage.
/// </summary>
public interface IGradeChangeLog
{
    Task<GradeChangePage> ReadAsync(
        Guid? courseOfferingId,
        IReadOnlyCollection<Guid>? allowedOfferingIds,
        Guid? studentId,
        Guid? assessmentItemId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        Guid? changedBy,
        int page,
        int pageSize,
        CancellationToken ct = default
    );
}
