namespace SectionHub.ArchitectureTests.Architecture;

/// <summary>
/// Cycle detection for a module graph. Shared by the Domain and the Application boundary tests
/// so the two cannot drift apart in what they call a cycle — and so the failure always names
/// the path, not just the fact.
/// </summary>
internal static class DependencyCycles
{
    /// <summary>
    /// The first cycle found, as <c>a -> b -> a</c>, or <c>null</c> when the graph is acyclic.
    /// </summary>
    public static IReadOnlyList<string>? Find(IReadOnlyDictionary<string, SortedSet<string>> graph)
    {
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var path = new List<string>();

        foreach (var node in graph.Keys)
            if (Walk(node) is { } cycle)
                return cycle;

        return null;

        List<string>? Walk(string node)
        {
            if (state.TryGetValue(node, out var visited))
                return visited == 1 ? [.. path, node] : null;

            state[node] = 1;
            path.Add(node);

            if (graph.TryGetValue(node, out var edges))
                foreach (var next in edges)
                    if (Walk(next) is { } cycle)
                        return cycle;

            path.RemoveAt(path.Count - 1);
            state[node] = 2;

            return null;
        }
    }
}
