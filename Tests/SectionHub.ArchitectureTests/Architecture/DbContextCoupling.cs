using Mono.Cecil;

namespace SectionHub.ArchitectureTests.Architecture;

/// <summary>A table an Application module touches, and the module that owns it.</summary>
internal readonly record struct TableAccess(string DbSet, string Owner)
{
    public override string ToString() => $"{DbSet} ({Owner})";
}

/// <summary>
/// The Application layer does not couple through module namespaces: every handler talks to
/// the shared <c>IAppDbContext</c>, so a namespace-level matrix reports perfect isolation and
/// hides all of it. This measures the real thing — which area reads, and which area writes,
/// which module's tables.
/// </summary>
/// <remarks>
/// An area is either a module (<c>Application.Modules.Sections</c>) or a shared helper
/// (<c>Application.Common.Academic</c>, <c>Application.Database.Extensions</c>). Shared
/// helpers are measured on purpose: a read tucked away in one is still a cross-module read,
/// and it must be just as visible as one written inside the module itself.
/// </remarks>
internal static class DbContextCoupling
{
    private const string ContextType = "Application.Database.IAppDbContext";
    private const string DbSetType = "Microsoft.EntityFrameworkCore.DbSet`1";
    private const string Root = "Application.Modules";

    /// <summary>Owner reported for a table that belongs to no domain module.</summary>
    public const string Infrastructure = "(infrastructure)";

    /// <summary>Methods that add or remove rows through a <c>DbSet&lt;T&gt;</c>.</summary>
    private static readonly string[] Mutating =
    [
        "Add",
        "AddAsync",
        "AddRange",
        "AddRangeAsync",
        "Remove",
        "RemoveRange",
        "Update",
        "UpdateRange",
    ];

    /// <summary>Bulk rewrites, which are extension methods on <c>IQueryable&lt;T&gt;</c>.</summary>
    private static readonly string[] Bulk =
    [
        "ExecuteDelete",
        "ExecuteDeleteAsync",
        "ExecuteUpdate",
        "ExecuteUpdateAsync",
    ];

    /// <summary>
    /// A record struct has no natural order, so <see cref="SortedSet{T}"/> needs one.
    /// </summary>
    private static readonly IComparer<TableAccess> Order = Comparer<TableAccess>.Create(
        (left, right) =>
        {
            var bySet = string.CompareOrdinal(left.DbSet, right.DbSet);

            return bySet != 0 ? bySet : string.CompareOrdinal(left.Owner, right.Owner);
        }
    );

    private static readonly Lazy<Coupling> Measured = new(Measure);

    /// <summary>DbSet property name -> the module that owns the entity type behind it.</summary>
    public static IReadOnlyDictionary<string, string> Owners() => Measured.Value.Owners;

    /// <summary>Application area -> the tables it reads, through <c>IAppDbContext</c>.</summary>
    public static IReadOnlyDictionary<string, SortedSet<TableAccess>> Reads() =>
        Measured.Value.Reads;

    /// <summary>
    /// Application module -> the tables it adds, removes or bulk-rewrites. Property edits on
    /// an already-loaded entity are invisible to IL, but loading it is a read, so reading a
    /// foreign table is always visible.
    /// </summary>
    public static IReadOnlyDictionary<string, SortedSet<TableAccess>> Writes() =>
        Measured.Value.Writes;

    private static Coupling Measure()
    {
        using var definition = ModuleDependencyGraph.Read(
            ModuleDependencyGraph.Assemblies["Application"]
        );

        var owners = BuildOwners(definition);
        var names = DbSetNames(definition);

        var reads = new Dictionary<string, SortedSet<TableAccess>>(
            StringComparer.OrdinalIgnoreCase
        );
        var writes = new Dictionary<string, SortedSet<TableAccess>>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var type in definition.MainModule.GetTypes())
        {
            var @namespace = ModuleDependencyGraph.NamespaceOf(type);
            var module = ModuleDependencyGraph.ModuleOf(@namespace, Root);

            // A module is declared up front, so its row exists even before it touches
            // anything. A shared helper appears only once one of them reaches a table.
            if (module is not null)
            {
                Ensure(reads, module);
                Ensure(writes, module);
            }

            var area = module ?? SharedAreaOf(@namespace);
            if (area is null)
                continue;

            foreach (var method in type.Methods)
            {
                if (!method.HasBody)
                    continue;

                foreach (var instruction in method.Body.Instructions)
                {
                    if (instruction.Operand is not MethodReference reference)
                        continue;

                    if (reference.DeclaringType?.FullName == ContextType)
                    {
                        if (ReadAccess(reference, owners) is { } read)
                            Ensure(reads, area).Add(read);
                    }
                    else if (WriteAccess(reference, names) is { } write)
                    {
                        Ensure(writes, area).Add(write);
                    }
                }
            }
        }

        return new Coupling(owners, reads, writes);
    }

    /// <summary>
    /// The area a shared helper belongs to: the first two namespace segments under
    /// <c>Application</c>, so <c>Application.Common.Academic.AcademicYearResolver</c> is
    /// <c>Common.Academic</c>.
    /// </summary>
    private static string? SharedAreaOf(string? @namespace)
    {
        const string Prefix = "Application.";

        if (@namespace is null || !@namespace.StartsWith(Prefix, StringComparison.Ordinal))
            return null;

        var segments = @namespace[Prefix.Length..].Split('.');

        return segments.Length >= 2 ? $"{segments[0]}.{segments[1]}" : segments[0];
    }

    private static SortedSet<TableAccess> Ensure(
        Dictionary<string, SortedSet<TableAccess>> matrix,
        string area
    )
    {
        if (!matrix.TryGetValue(area, out var set))
            matrix[area] = set = new SortedSet<TableAccess>(Order);

        return set;
    }

    private static IReadOnlyDictionary<string, string> BuildOwners(AssemblyDefinition definition)
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var property in FindType(definition, ContextType).Properties)
        {
            if (
                property.PropertyType is not GenericInstanceType generic
                || generic.GenericArguments.Count != 1
            )
                continue;

            owners[property.Name] = OwnerOf(generic.GenericArguments[0]);
        }

        return owners;
    }

    /// <summary>Entity full name -> DbSet property name, so writes read like reads.</summary>
    private static IReadOnlyDictionary<string, string> DbSetNames(AssemblyDefinition definition)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var property in FindType(definition, ContextType).Properties)
        {
            if (
                property.PropertyType is not GenericInstanceType generic
                || generic.GenericArguments.Count != 1
            )
                continue;

            if (generic.GenericArguments[0].FullName is { } entity)
                names[entity] = property.Name;
        }

        return names;
    }

    private static TableAccess? ReadAccess(
        MethodReference reference,
        IReadOnlyDictionary<string, string> owners
    )
    {
        var name = reference.Name;

        if (name.StartsWith("get_", StringComparison.Ordinal))
        {
            var property = name[4..];

            return owners.TryGetValue(property, out var owner)
                ? new TableAccess(property, owner)
                : null;
        }

        // context.Set<T>() — nothing else on the interface is a table.
        if (
            name == "Set"
            && reference is GenericInstanceMethod generic
            && generic.GenericArguments.Count == 1
        )
        {
            var entity = generic.GenericArguments[0];

            return new TableAccess(entity.Name, OwnerOf(entity));
        }

        return null;
    }

    private static TableAccess? WriteAccess(
        MethodReference reference,
        IReadOnlyDictionary<string, string> names
    )
    {
        var name = reference.Name;

        if (
            Mutating.Contains(name, StringComparer.Ordinal)
            && reference.DeclaringType is GenericInstanceType set
            && set.ElementType.FullName == DbSetType
            && set.GenericArguments.Count == 1
        )
            return Access(set.GenericArguments[0], names);

        if (
            Bulk.Contains(name, StringComparer.Ordinal)
            && reference is GenericInstanceMethod bulk
            && bulk.GenericArguments.Count == 1
        )
            return Access(bulk.GenericArguments[0], names);

        return null;
    }

    private static TableAccess Access(
        TypeReference entity,
        IReadOnlyDictionary<string, string> names
    ) =>
        new(
            entity.FullName is { } fullName && names.TryGetValue(fullName, out var property)
                ? property
                : entity.Name,
            OwnerOf(entity)
        );

    private static string OwnerOf(TypeReference entity) =>
        ModuleDependencyGraph.ModuleOf(ModuleDependencyGraph.NamespaceOf(entity), "Domain.Modules")
        ?? Infrastructure;

    private static TypeDefinition FindType(AssemblyDefinition definition, string fullName) =>
        definition.MainModule.GetTypes().First(type => type.FullName == fullName);

    private sealed record Coupling(
        IReadOnlyDictionary<string, string> Owners,
        IReadOnlyDictionary<string, SortedSet<TableAccess>> Reads,
        IReadOnlyDictionary<string, SortedSet<TableAccess>> Writes
    );
}
