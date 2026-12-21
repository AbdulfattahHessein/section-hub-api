using System.Text.RegularExpressions;
using Xunit;

namespace SectionHub.ArchitectureTests.Architecture;

/// <summary>
/// The onion, and the namespace layout that keeps it honest. These are the rules that
/// would have caught the two mistakes we just fixed by hand: a Domain entity declared in
/// <c>Domain.Notifications</c> instead of <c>Domain.Modules.Notifications</c>, and modules
/// reaching into each other's tables.
/// </summary>
public sealed class LayerTests
{
    /// <summary>Modules the Application layer is allowed to expose. Adding one is a decision.</summary>
    private static readonly string[] DeclaredApplicationModules =
    [
        "Academic",
        "Attendance",
        "Curriculum",
        "Dashboard",
        "Grading",
        "Identity",
        "Lookup",
        "Notifications",
        "Sections",
        "Students",
        "Swaps",
        "Timetable",
        "Venues",
    ];

    /// <summary>
    /// The Domain may only live in <c>Domain.Common</c> or <c>Domain.Modules.&lt;Module&gt;</c>.
    /// A whitelist rather than a depth check, so a stray <c>Domain.Notifications</c> fails
    /// even though its depth looks fine.
    /// </summary>
    private static readonly Regex DeclaredDomainNamespaces = new(
        @"^(Domain\.Common(\..+)?|Domain\.Modules\.[A-Za-z]+)$",
        RegexOptions.Compiled
    );

    [Fact]
    public void Domain_depends_on_nothing_but_the_language()
    {
        AssertDoesNotReference(
            "Domain",
            "Microsoft.EntityFrameworkCore",
            "Microsoft.Data.SqlClient",
            "MediatR",
            "Application",
            "Database",
            "Infrastructure",
            "Api"
        );
    }

    [Fact]
    public void Application_does_not_reference_the_layers_above_it()
    {
        AssertDoesNotReference("Application", "Database", "Infrastructure", "Api");
    }

    [Fact]
    public void Database_does_not_reference_the_layers_above_it()
    {
        AssertDoesNotReference("Database", "Infrastructure", "Api");
    }

    [Fact]
    public void Infrastructure_does_not_reference_the_api()
    {
        AssertDoesNotReference("Infrastructure", "Api");
    }

    [Fact]
    public void Domain_types_only_live_in_declared_namespaces()
    {
        var offenders = ModuleDependencyGraph
            .Namespaces(ModuleDependencyGraph.Assemblies["Domain"])
            .Where(ns => !DeclaredDomainNamespaces.IsMatch(ns))
            .ToList();

        Assert.True(
            offenders.Count == 0,
            "Undeclared Domain namespaces: "
                + string.Join(", ", offenders)
                + "\nExpected Domain.Common[.*] or Domain.Modules.<Module>."
        );
    }

    [Fact]
    public void Application_modules_are_declared()
    {
        var actual = ModuleDependencyGraph
            .Namespaces(ModuleDependencyGraph.Assemblies["Application"])
            .Select(ns => ModuleDependencyGraph.ModuleOf(ns, "Application.Modules"))
            .Where(module => module is not null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(module => module, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(
            DeclaredApplicationModules.OrderBy(module => module, StringComparer.Ordinal),
            actual
        );
    }

    private static void AssertDoesNotReference(string assemblyName, params string[] forbidden)
    {
        var references = ModuleDependencyGraph.AssemblyReferences(
            ModuleDependencyGraph.Assemblies[assemblyName]
        );

        var offenders = references
            .Where(reference =>
                forbidden.Any(rule =>
                    reference.Equals(rule, StringComparison.OrdinalIgnoreCase)
                    || reference.StartsWith(rule + ".", StringComparison.OrdinalIgnoreCase)
                )
            )
            .ToList();

        Assert.True(
            offenders.Count == 0,
            $"{assemblyName} must not reference [{string.Join(", ", offenders)}]."
                + $"\nAll references: [{string.Join(", ", references)}]"
        );
    }
}
