using System.Text.Json;
using Application.Modules.Grading.GradeChanges;
using Database.Auditing;
using Microsoft.EntityFrameworkCore;

namespace Database.Auditing;

/// <summary>
/// Turns the raw write-audit rows for a grade record into a readable history: student name,
/// item title, the score before and after, and who wrote it. Rows whose record has since been
/// deleted are read back out of the stored JSON, so a deleted grade still shows in the history.
/// </summary>
internal sealed class GradeChangeLog(AppDbContext context) : IGradeChangeLog
{
    private const string Entity = nameof(Domain.Modules.Grading.StudentGradeRecord);
    private const string SystemActor = "النظام";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<GradeChangePage> ReadAsync(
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
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = context.Set<AuditLog>().AsNoTracking().Where(a => a.EntityName == Entity);

        if (from.HasValue)
            query = query.Where(a => a.Timestamp >= from.Value);
        if (to.HasValue)
            query = query.Where(a => a.Timestamp <= to.Value);
        if (changedBy.HasValue)
        {
            var actor = changedBy.Value.ToString();
            query = query.Where(a => a.UserId == actor);
        }

        // The trail stores the record id as text, so a filtered read narrows the candidate ids
        // first and matches those, instead of casting every row's text to a Guid in SQL.
        if (
            studentId.HasValue
            || assessmentItemId.HasValue
            || courseOfferingId.HasValue
            || allowedOfferingIds is not null
        )
        {
            var records = context.StudentGradeRecords.AsNoTracking();
            if (allowedOfferingIds is not null)
            {
                if (allowedOfferingIds.Count == 0)
                    return new GradeChangePage([], 0, page, pageSize, []);

                records = records.Where(r =>
                    allowedOfferingIds.Contains(r.AssessmentItem.CourseOfferingId)
                );
            }
            if (studentId.HasValue)
                records = records.Where(r => r.StudentId == studentId.Value);
            if (assessmentItemId.HasValue)
                records = records.Where(r => r.AssessmentItemId == assessmentItemId.Value);
            if (courseOfferingId.HasValue)
                records = records.Where(r =>
                    r.AssessmentItem.CourseOfferingId == courseOfferingId.Value
                );

            var ids = await records.Select(r => r.Id.ToString()).ToListAsync(ct);
            query = query.Where(a => ids.Contains(a.EntityId));
        }

        var scopedActorIds = await query
            .Select(a => a.UserId)
            .Distinct()
            .ToListAsync(ct);

        var actorGuids = scopedActorIds
            .Select(id => Guid.TryParse(id, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToList();

        var actorNames = await context
            .Users.AsNoTracking()
            .Where(u => actorGuids.Contains(u.Id))
            .Select(u => new { u.Id, u.Name })
            .ToListAsync(ct);

        var actorList = actorNames
            .Select(u => new GradeChangeActor(u.Id, u.Name))
            .OrderBy(u => u.Name)
            .ToList();

        var total = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(a => a.Timestamp)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        if (rows.Count == 0)
            return new GradeChangePage([], total, page, pageSize, actorList);

        var gradeIds = rows
            .Select(r => Guid.TryParse(r.EntityId, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        var live = await context
            .StudentGradeRecords.AsNoTracking()
            .Where(r => gradeIds.Contains(r.Id))
            .Select(r => new
            {
                r.Id,
                r.StudentId,
                StudentName = r.Student.Name,
                r.Student.UniversityCode,
                ItemTitle = r.AssessmentItem.Title,
            })
            .ToDictionaryAsync(x => x.Id, ct);

        var actorIds = rows
            .Select(r => Guid.TryParse(r.UserId, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        var actors = await context
            .Users.AsNoTracking()
            .Where(u => actorIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name })
            .ToDictionaryAsync(x => x.Id, x => x.Name, ct);

        var result = new List<GradeChangeRow>(rows.Count);

        foreach (var row in rows)
        {
            var deleted = false;
            Guid student = Guid.Empty;
            string studentName = "—";
            string? code = null;
            string itemTitle = "—";

            if (Guid.TryParse(row.EntityId, out var gradeId) && live.TryGetValue(gradeId, out var found))
            {
                student = found.StudentId;
                studentName = found.StudentName;
                code = found.UniversityCode;
                itemTitle = found.ItemTitle;
            }
            else
            {
                deleted = true;
                var old = Parse(row.OldValues);
                var added = Parse(row.NewValues);
                if (Guid.TryParse(Value(old, added, "StudentId"), out var parsedStudent))
                    student = parsedStudent;
                if (Guid.TryParse(Value(old, added, "AssessmentItemId"), out var parsedItem))
                {
                    itemTitle = await ItemTitleAsync(parsedItem, ct);
                }
            }

            var actorName =
                Guid.TryParse(row.UserId, out var actor) && actors.TryGetValue(actor, out var name)
                    ? name
                    : SystemActor;

            result.Add(
                new GradeChangeRow(
                    row.Timestamp,
                    Guid.TryParse(row.EntityId, out var gid) ? gid : Guid.Empty,
                    studentName,
                    code,
                    itemTitle,
                    ReadScore(row.OldValues),
                    ReadScore(row.NewValues),
                    actorName,
                    deleted ? "Deleted" : row.Action,
                    row.Reason
                )
            );
        }

        // The stored rows carry ids only; resolve the student names the deleted rows could not.
        var missing = result
            .Where(r => r.StudentName == "—" && r.GradeRecordId != Guid.Empty)
            .ToList();
        if (missing.Count > 0)
        {
            var ids = missing.Select(r => r.GradeRecordId).Distinct().ToList();
            var names = await context
                .StudentGradeRecords.AsNoTracking()
                .Where(r => ids.Contains(r.Id))
                .Select(r => new { r.Id, r.Student.Name })
                .ToDictionaryAsync(x => x.Id, x => x.Name, ct);

            for (var i = 0; i < result.Count; i++)
            {
                if (result[i].StudentName == "—" && names.TryGetValue(result[i].GradeRecordId, out var n))
                    result[i] = result[i] with { StudentName = n };
            }
        }

        return new GradeChangePage(result, total, page, pageSize, actorList);
    }

    private async Task<string> ItemTitleAsync(Guid itemId, CancellationToken ct) =>
        await context
            .AssessmentItems.AsNoTracking()
            .Where(i => i.Id == itemId)
            .Select(i => i.Title)
            .FirstOrDefaultAsync(ct)
        ?? "—";

    private static Dictionary<string, JsonElement> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string? Value(
        Dictionary<string, JsonElement> old,
        Dictionary<string, JsonElement> added,
        string key
    )
    {
        if (added.TryGetValue(key, out var a) && a.ValueKind == JsonValueKind.String)
            return a.GetString();
        if (old.TryGetValue(key, out var o) && o.ValueKind == JsonValueKind.String)
            return o.GetString();
        return null;
    }

    private static decimal? ReadScore(string? json)
    {
        var values = Parse(json);
        if (values.TryGetValue("Score", out var score) && score.ValueKind == JsonValueKind.Number)
            return score.GetDecimal();
        return null;
    }
}
