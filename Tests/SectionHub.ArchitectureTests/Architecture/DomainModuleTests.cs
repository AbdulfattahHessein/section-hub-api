using Xunit;

namespace SectionHub.ArchitectureTests.Architecture;

/// <summary>
/// Locks the Domain module structure we deliberately settled on. Every edge below is a
/// navigation property the model needs — nothing is accidental — so a new edge has to be
/// reviewed and declared here before it is allowed to exist.
/// </summary>
public sealed class DomainModuleTests
{
    private const string Root = "Domain.Modules";

    private static readonly IReadOnlyDictionary<string, SortedSet<string>> Graph =
        ModuleDependencyGraph.Build(ModuleDependencyGraph.Assemblies["Domain"], Root);

    /// <summary>
    /// The architecture, written down: a module may only reference the modules on its
    /// right-hand side.
    /// </summary>
    private static readonly Dictionary<string, string[]> Allowed = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        // Reference data.
        ["Academic"] = ["Identity"], // CourseOffering.LeadInstructor

        // Structure.
        ["Sections"] = ["Academic", "Curriculum", "Identity", "Venues"],
        ["Curriculum"] = ["Academic"],

        // Outcomes.
        ["Attendance"] = ["Identity", "Sections"],
        ["Grading"] = ["Academic", "Curriculum", "Identity", "Sections"], // AssessmentItem.CurriculumWeek

        // Leaves: they own concepts and depend on no other module.
        ["Identity"] = [],
        ["Notifications"] = [],
        ["Venues"] = [],
    };

    public static TheoryData<string, string> ForbiddenEdges()
    {
        var data = new TheoryData<string, string>();

        foreach (var (module, allowed) in Allowed)
        foreach (var other in Allowed.Keys)
            if (
                !other.Equals(module, StringComparison.OrdinalIgnoreCase)
                && !allowed.Contains(other, StringComparer.OrdinalIgnoreCase)
            )
                data.Add(module, other);

        return data;
    }

    [Fact]
    public void The_declared_modules_are_exactly_the_ones_that_exist()
    {
        Assert.Equal(
            Allowed.Keys.OrderBy(module => module, StringComparer.Ordinal),
            Graph.Keys.OrderBy(module => module, StringComparer.Ordinal)
        );
    }

    [Theory]
    [MemberData(nameof(ForbiddenEdges))]
    public void A_domain_module_does_not_reference_a_forbidden_module(string from, string to)
    {
        var edges = Graph[from];

        Assert.False(
            edges.Contains(to),
            $"{Root}.{from} references {Root}.{to}, which is not part of the declared"
                + $" architecture.\n{from} actually depends on: [{string.Join(", ", edges)}]"
                + "\nIf the edge is legitimate, add it to the Allowed map in this test."
        );
    }

    [Fact]
    public void The_domain_module_graph_is_acyclic()
    {
        var cycle = FindCycle(Graph);

        Assert.True(
            cycle is null,
            cycle is null ? null : "Dependency cycle: " + string.Join(" -> ", cycle)
        );
    }

    private static List<string>? FindCycle(IReadOnlyDictionary<string, SortedSet<string>> graph)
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
