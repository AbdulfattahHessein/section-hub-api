using Xunit;

namespace SectionHub.ArchitectureTests.Architecture;

/// <summary>
/// The Application module graph. It is nearly flat on purpose: handlers talk to the shared
/// <c>IAppDbContext</c> rather than to each other's namespaces, so most coupling shows up in
/// the table matrix (<see cref="TableCouplingTests"/>) instead. That is exactly why an edge
/// that does appear here has to be pinned — a new one must be a decision someone made, not
/// something that arrives with a feature.
/// </summary>
/// <remarks>
/// One hand-off can cross a table boundary without showing up as an edge: when module A calls
/// a helper that module B declares, the write is attributed to B (the reader attributes IL to
/// the module that declares the code) while A's unit of work performs it. That is the intended
/// shape for work that has to be atomic across two modules — minting a student account while
/// enrolling it, for instance — which is why the call itself is declared here.
/// </remarks>
public sealed class ApplicationModuleTests
{
    private const string Root = "Application.Modules";

    private static readonly IReadOnlyDictionary<string, SortedSet<string>> Graph =
        ModuleDependencyGraph.Build(ModuleDependencyGraph.Assemblies["Application"], Root);

    /// <summary>
    /// Which sibling module each Application module may reach. Only one edge exists today:
    /// the enrolment import hands account creation to Identity and keeps its own
    /// <c>SaveChangesAsync</c>, so the account and its enrolment commit together or not at all.
    /// </summary>
    private static readonly Dictionary<string, string[]> Allowed = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["Academic"] = [],
        ["Attendance"] = [],
        ["Curriculum"] = [],
        ["Dashboard"] = [],
        ["Grading"] = [],
        ["Identity"] = [],

        ["Lookup"] = [],
        ["Notifications"] = [],

        // Sections\Enrollments\Import.cs -> Identity.Users.StudentAccounts
        ["Sections"] = ["Identity"],

        // Swaps\Proposals\Approve.cs -> Sections.Enrollments.SectionEnrollmentMover:
        // the exchange owns the proposal, the sections module owns the enrolment rows,
        // and the move has to commit inside the approval's transaction.
        ["Swaps"] = ["Sections"],

        ["Students"] = [],
        ["Timetable"] = [],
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
    public void A_module_does_not_reference_a_forbidden_module(string from, string to)
    {
        var edges = Graph[from];

        Assert.False(
            edges.Contains(to),
            $"{Root}.{from} references {Root}.{to}, which is not part of the declared"
                + $" architecture.\n{from} actually depends on: [{string.Join(", ", edges)}]"
                + "\nIf the edge is legitimate, add it to the Allowed map in this test, with the"
                + " reason the two modules have to be that close."
        );
    }

    [Fact]
    public void The_application_module_graph_is_acyclic()
    {
        var cycle = DependencyCycles.Find(Graph);

        Assert.True(
            cycle is null,
            cycle is null ? null : "Dependency cycle: " + string.Join(" -> ", cycle)
        );
    }

    /// <summary>
    /// The other half of the contract: an edge nothing uses is a permission waiting to be
    /// abused, so it is removed promptly.
    /// </summary>
    [Fact]
    public void A_declared_edge_is_actually_used()
    {
        var unused = new List<string>();

        foreach (var (module, allowed) in Allowed)
        foreach (var owner in allowed)
            if (!Graph[module].Contains(owner))
                unused.Add($"{module} -> {owner}");

        Assert.True(
            unused.Count == 0,
            "These edges are declared but never taken; tighten Allowed in this test:\n  "
                + string.Join("\n  ", unused)
        );
    }
}
