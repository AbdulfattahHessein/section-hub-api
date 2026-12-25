using System.Text.Json;
using Application.Modules.Grading.GradeChanges;
using Database.Auditing;
using Microsoft.EntityFrameworkCore;

namespace Database.Auditing;

/// <summary>
/// The write side of the grade history: the reason a change was made, and the value it replaced.
/// The audit rows themselves are produced by the persistence interceptor; this only annotates
/// the row it just wrote and reads back what came before.
/// </summary>
internal sealed class GradeChangeWriter(AppDbContext context) : IGradeChangeWriter
{
    private const string Entity = nameof(Domain.Modules.Grading.StudentGradeRecord);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task AttachReasonAsync(Guid gradeRecordId, string reason, CancellationToken ct = default)
    {
        var trimmed = reason.Trim();
        if (trimmed.Length == 0)
            return;

        var row = await context
            .Set<AuditLog>()
            .Where(a => a.EntityName == Entity && a.EntityId == gradeRecordId.ToString())
            .OrderByDescending(a => a.Timestamp)
            .ThenByDescending(a => a.Id)
            .FirstOrDefaultAsync(ct);

        if (row is null)
            return;

        row.Reason = trimmed.Length > 500 ? trimmed[..500] : trimmed;
        await context.SaveChangesAsync(ct);
    }

    public async Task<decimal?> PreviousScoreAsync(Guid gradeRecordId, CancellationToken ct = default)
    {
        var rows = await context
            .Set<AuditLog>()
            .AsNoTracking()
            .Where(a => a.EntityName == Entity && a.EntityId == gradeRecordId.ToString())
            .OrderByDescending(a => a.Timestamp)
            .ThenByDescending(a => a.Id)
            .Take(5)
            .ToListAsync(ct);

        foreach (var row in rows)
        {
            var old = ReadScore(row.OldValues);
            if (old is not null)
                return old;
        }

        return null;
    }

    private static decimal? ReadScore(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, Json);
            if (values is not null && values.TryGetValue("Score", out var score)
                && score.ValueKind == JsonValueKind.Number)
                return score.GetDecimal();
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
