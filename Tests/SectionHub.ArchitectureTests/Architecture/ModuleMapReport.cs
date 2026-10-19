using Xunit;
using Xunit.Abstractions;

namespace SectionHub.ArchitectureTests.Architecture;

/// <summary>
/// Prints the dependency matrices the other tests assert on, so the architecture stays
/// readable without opening the code. Run with
/// <c>dotnet test -l "console;verbosity=detailed"</c> to see it.
/// </summary>
public sealed class ModuleMapReport(ITestOutputHelper output)
{
    [Fact]
    public void Prints_the_dependency_matrix()
    {
        ModuleMap("Domain.Modules", "Domain");
        ModuleMap("Application.Modules", "Application");
        TableAccess();
    }

    private void ModuleMap(string rootNamespace, string assemblyName)
    {
        var graph = ModuleDependencyGraph.Build(
            ModuleDependencyGraph.Assemblies[assemblyName],
            rootNamespace
        );

        output.WriteLine(rootNamespace);
        output.WriteLine(new string('-', rootNamespace.Length));

        foreach (var (module, edges) in graph.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var dependencies = edges.Count == 0 ? "(leaf)" : string.Join(", ", edges);
            output.WriteLine($"  {module, -14} -> {dependencies}");
        }

        output.WriteLine(string.Empty);
    }

    private void TableAccess()
    {
        const string Title = "Application.Modules -> tables reached through IAppDbContext";

        output.WriteLine(Title);
        output.WriteLine(new string('-', Title.Length));
        output.WriteLine(
            "  (namespace-level coupling above is nil because handlers couple through the"
                + " shared IAppDbContext, not through each other's namespaces)"
        );

        var usage = DbContextCoupling.Reads();

        foreach (
            var (module, accesses) in usage.OrderBy(entry => entry.Key, StringComparer.Ordinal)
        )
        {
            var owners = accesses
                .Select(access => access.Owner)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(owner => owner, StringComparer.Ordinal);

            output.WriteLine($"  {module, -14} -> {string.Join(", ", owners)}");
            output.WriteLine(
                $"  {"", -14}    {string.Join(", ", accesses.OrderBy(a => a.DbSet, StringComparer.Ordinal))}"
            );
        }

        output.WriteLine(string.Empty);

        const string WritesTitle = "Application.Modules -> tables written";

        output.WriteLine(WritesTitle);
        output.WriteLine(new string('-', WritesTitle.Length));

        foreach (
            var (module, accesses) in DbContextCoupling
                .Writes()
                .OrderBy(entry => entry.Key, StringComparer.Ordinal)
        )
        {
            var foreign = accesses
                .Where(access => !access.Owner.Equals(module, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var verdict =
                foreign.Count == 0
                    ? "own tables only"
                    : "*** FOREIGN: " + string.Join(", ", foreign);

            output.WriteLine($"  {module, -14} -> {verdict}");
            output.WriteLine(
                $"  {"", -14}    {string.Join(", ", accesses.OrderBy(a => a.DbSet, StringComparer.Ordinal))}"
            );
        }

        output.WriteLine(string.Empty);
    }
}
