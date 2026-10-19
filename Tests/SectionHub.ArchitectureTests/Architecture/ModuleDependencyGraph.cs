using System.Reflection;
using Mono.Cecil;

namespace SectionHub.ArchitectureTests.Architecture;

/// <summary>
/// Answers one question about a compiled assembly: which module namespaces does each
/// module namespace actually reference? It reads the IL, not the source, so it also
/// catches references written fully qualified inside method bodies
/// (e.g. <c>Domain.Modules.Identity.User.Errors.Forbidden()</c>), which a plain
/// <c>using</c> scan would miss.
/// </summary>
internal static class ModuleDependencyGraph
{
    /// <summary>
    /// The solution assemblies, loaded by simple name — project references copy them
    /// next to the tests.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, Assembly> Assemblies = new Dictionary<
        string,
        Assembly
    >(StringComparer.OrdinalIgnoreCase)
    {
        ["Domain"] = Assembly.Load("Domain"),
        ["Application"] = Assembly.Load("Application"),
        ["Database"] = Assembly.Load("Database"),
        ["Infrastructure"] = Assembly.Load("Infrastructure"),
    };

    public static AssemblyDefinition Read(Assembly assembly) =>
        AssemblyDefinition.ReadAssembly(assembly.Location);

    /// <summary>Every namespace declared in the assembly, sorted.</summary>
    public static IReadOnlyList<string> Namespaces(Assembly assembly)
    {
        using var definition = Read(assembly);

        return
        [
            .. definition
                .MainModule.GetTypes()
                .Select(NamespaceOf)
                .Where(ns => ns is not null)
                .Select(ns => ns!)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(ns => ns, StringComparer.Ordinal),
        ];
    }

    /// <summary>Simple names of the assemblies this assembly was compiled against.</summary>
    public static IReadOnlyList<string> AssemblyReferences(Assembly assembly)
    {
        using var definition = Read(assembly);

        return [.. definition.MainModule.AssemblyReferences.Select(reference => reference.Name)];
    }

    /// <summary>
    /// The namespace a type really lives in. Nested types — which is where every async
    /// handler's body ends up (<c>&lt;Handle&gt;d__4</c>) — report an empty namespace
    /// themselves, so walk up to the outermost declaring type.
    /// </summary>
    public static string? NamespaceOf(TypeReference? type)
    {
        var current = type;

        while (current is not null && current.IsNested && current.DeclaringType is not null)
            current = current.DeclaringType;

        return string.IsNullOrEmpty(current?.Namespace) ? null : current.Namespace;
    }

    /// <summary>
    /// Builds the module graph: a row per direct child of <paramref name="rootNamespace"/>
    /// and the set of sibling modules it depends on.
    /// </summary>
    public static IReadOnlyDictionary<string, SortedSet<string>> Build(
        Assembly assembly,
        string rootNamespace
    )
    {
        using var definition = Read(assembly);

        return Build(definition, rootNamespace);
    }

    public static IReadOnlyDictionary<string, SortedSet<string>> Build(
        AssemblyDefinition definition,
        string rootNamespace
    )
    {
        var graph = new Dictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var type in definition.MainModule.GetTypes())
        {
            var module = ModuleOf(NamespaceOf(type), rootNamespace);
            if (module is null)
                continue;

            if (!graph.TryGetValue(module, out var edges))
                graph[module] = edges = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var referenced in ReferencedNamespaces(type))
            {
                var other = ModuleOf(referenced, rootNamespace);
                if (other is not null && !other.Equals(module, StringComparison.OrdinalIgnoreCase))
                    edges.Add(other);
            }
        }

        return graph;
    }

    /// <summary>
    /// The module a namespace belongs to: <c>Domain.Modules.Identity.Sub</c> with root
    /// <c>Domain.Modules</c> is <c>Identity</c>. Returns null for the root itself and for
    /// namespaces outside it.
    /// </summary>
    public static string? ModuleOf(string? namespaceName, string rootNamespace)
    {
        if (string.IsNullOrEmpty(namespaceName))
            return null;

        if (!namespaceName.StartsWith(rootNamespace + ".", StringComparison.Ordinal))
            return null;

        var rest = namespaceName[(rootNamespace.Length + 1)..];
        var separator = rest.IndexOf('.');
        var module = separator < 0 ? rest : rest[..separator];

        return module.Length == 0 ? null : module;
    }

    private static IEnumerable<string> ReferencedNamespaces(TypeDefinition type)
    {
        if (NamespaceOf(type.BaseType) is { } baseNamespace)
            yield return baseNamespace;

        foreach (var implementation in type.Interfaces)
            if (NamespaceOf(implementation.InterfaceType) is { } interfaceNamespace)
                yield return interfaceNamespace;

        foreach (var field in type.Fields)
        foreach (var ns in TypeNamespaces(field.FieldType))
            yield return ns;

        foreach (var property in type.Properties)
        foreach (var ns in TypeNamespaces(property.PropertyType))
            yield return ns;

        foreach (var method in type.Methods)
        {
            foreach (var ns in TypeNamespaces(method.ReturnType))
                yield return ns;

            foreach (var parameter in method.Parameters)
            foreach (var ns in TypeNamespaces(parameter.ParameterType))
                yield return ns;

            if (!method.HasBody)
                continue;

            foreach (var instruction in method.Body.Instructions)
            foreach (var ns in OperandNamespaces(instruction.Operand))
                yield return ns;
        }

        foreach (var attribute in type.CustomAttributes)
            if (NamespaceOf(attribute.AttributeType) is { } attributeNamespace)
                yield return attributeNamespace;

        foreach (var attribute in type.GenericParameters.SelectMany(p => p.CustomAttributes))
            if (NamespaceOf(attribute.AttributeType) is { } genericAttributeNamespace)
                yield return genericAttributeNamespace;
    }

    private static IEnumerable<string> OperandNamespaces(object? operand)
    {
        switch (operand)
        {
            case TypeReference type:
                foreach (var ns in TypeNamespaces(type))
                    yield return ns;
                break;

            case MethodReference method:
                if (NamespaceOf(method.DeclaringType) is { } declaringNamespace)
                    yield return declaringNamespace;

                foreach (var ns in TypeNamespaces(method.ReturnType))
                    yield return ns;

                foreach (var parameter in method.Parameters)
                foreach (var ns in TypeNamespaces(parameter.ParameterType))
                    yield return ns;
                break;

            case FieldReference field:
                if (NamespaceOf(field.DeclaringType) is { } fieldNamespace)
                    yield return fieldNamespace;

                foreach (var ns in TypeNamespaces(field.FieldType))
                    yield return ns;
                break;
        }
    }

    /// <summary>
    /// Every namespace mentioned by a type reference, unwrapping generics, arrays,
    /// by-refs and generic parameter constraints.
    /// </summary>
    private static IEnumerable<string> TypeNamespaces(TypeReference? type) =>
        TypeNamespaces(type, new HashSet<string>(StringComparer.Ordinal));

    /// <remarks>
    /// <paramref name="visited"/> breaks the cycle a self-referencing constraint creates
    /// (<c>where T : IComparable&lt;T&gt;</c> expands T to IComparable&lt;T&gt; to T ...).
    /// Namespaces are collected into a set by the caller, so suppressing a repeat is free.
    /// </remarks>
    private static IEnumerable<string> TypeNamespaces(TypeReference? type, HashSet<string> visited)
    {
        while (type is not null)
        {
            if (!visited.Add(type.FullName ?? type.Name))
                yield break;

            if (NamespaceOf(type) is { } declared)
                yield return declared;

            switch (type)
            {
                case GenericInstanceType generic:
                    foreach (var argument in generic.GenericArguments)
                    foreach (var ns in TypeNamespaces(argument, visited))
                        yield return ns;
                    yield break;

                case GenericParameter parameter:
                    foreach (var constraint in parameter.Constraints)
                    foreach (var ns in TypeNamespaces(constraint.ConstraintType, visited))
                        yield return ns;
                    yield break;

                case ArrayType array:
                    type = array.ElementType;
                    continue;

                case ByReferenceType byReference:
                    type = byReference.ElementType;
                    continue;

                case PointerType pointer:
                    type = pointer.ElementType;
                    continue;

                case RequiredModifierType requiredModifier:
                    type = requiredModifier.ElementType;
                    continue;

                case OptionalModifierType optionalModifier:
                    type = optionalModifier.ElementType;
                    continue;

                case PinnedType pinned:
                    type = pinned.ElementType;
                    continue;

                default:
                    yield break;
            }
        }
    }
}
