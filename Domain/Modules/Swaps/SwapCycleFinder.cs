namespace Domain.Modules.Swaps;

/// <summary>One pending request as the matcher sees it: a directed edge between sections.</summary>
public sealed record SwapEdge(
    Guid RequestId,
    Guid StudentId,
    Guid FromSectionId,
    Guid ToSectionId,
    DateTimeOffset CreatedAt
);

/// <summary>
/// Finds section-exchange cycles among pending requests: direct swaps (two
/// students) and rings of any length up to a cap. Pure and deterministic - the
/// caller owns the database and the proposal workflow.
/// </summary>
/// <remarks>
/// A cycle of edges S1→S2→…→Sn→S1 guarantees the two invariants the business
/// needs: every participant's target section is vacated by another participant,
/// and every section loses one student and gains one (its count never changes).
/// </remarks>
public static class SwapCycleFinder
{
    /// <summary>Bounds a pathological graph; a real offering has tens of edges.</summary>
    private const int MaxSteps = 50_000;

    /// <summary>
    /// The non-overlapping cycles to propose, oldest request first: a cycle is
    /// ordered by its oldest edge, so FIFO is a property of this function, not of
    /// its caller. A student appears in at most one returned cycle.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<SwapEdge>> Find(
        IReadOnlyList<SwapEdge> edges,
        int maxLength
    )
    {
        if (maxLength < 2)
            return [];

        var usable = edges.Where(e => e.FromSectionId != e.ToSectionId).ToList();
        if (usable.Count < 2)
            return [];

        var bySection = usable
            .GroupBy(e => e.FromSectionId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(e => e.CreatedAt).ThenBy(e => e.RequestId).ToList()
            );

        // Same cycle can be walked from any of its edges; the anchor rule keeps one.
        var cycles = new Dictionary<string, List<SwapEdge>>(StringComparer.Ordinal);
        var steps = 0;

        foreach (var first in usable.OrderBy(e => e.CreatedAt).ThenBy(e => e.RequestId))
        {
            var path = new List<SwapEdge> { first };
            var visited = new HashSet<Guid> { first.FromSectionId };

            Walk(first);

            void Walk(SwapEdge edge)
            {
                if (++steps > MaxSteps)
                    return;

                var nextSection = edge.ToSectionId;

                if (path.Count >= 2 && nextSection == path[0].FromSectionId)
                {
                    if (IsAnchor(path))
                        cycles.TryAdd(KeyOf(path), [.. path]);
                    return;
                }

                if (path.Count >= maxLength || !visited.Add(nextSection))
                    return;

                if (bySection.TryGetValue(nextSection, out var next))
                {
                    foreach (var candidate in next)
                    {
                        path.Add(candidate);
                        Walk(candidate);
                        path.RemoveAt(path.Count - 1);
                    }
                }

                visited.Remove(nextSection);
            }
        }

        var usedStudents = new HashSet<Guid>();
        var selected = new List<IReadOnlyList<SwapEdge>>();

        foreach (
            var cycle in cycles
                .Values.OrderBy(c => c.Min(e => e.CreatedAt))
                .ThenBy(c => c.Count)
                .ThenBy(KeyOf)
        )
        {
            if (cycle.Any(e => usedStudents.Contains(e.StudentId)))
                continue;

            foreach (var edge in cycle)
                usedStudents.Add(edge.StudentId);

            selected.Add(cycle);
        }

        return selected;
    }

    /// <summary>The cycle is recorded from its oldest edge so it has one name.</summary>
    private static bool IsAnchor(List<SwapEdge> path) =>
        path.All(e =>
            e.CreatedAt > path[0].CreatedAt
            || (
                e.CreatedAt == path[0].CreatedAt
                && string.CompareOrdinal(e.RequestId.ToString(), path[0].RequestId.ToString()) >= 0
            )
        );

    private static string KeyOf(IEnumerable<SwapEdge> cycle) =>
        string.Join(
            '|',
            cycle.Select(e => e.RequestId.ToString()).OrderBy(x => x, StringComparer.Ordinal)
        );
}
