using Application;
using Application.Common.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Mono.Cecil;
using Xunit;

namespace SectionHub.ArchitectureTests.Architecture;

/// <summary>
/// The outbox delivers by publishing a MediatR notification and marking the row Processed —
/// whether or not anything listened. A payload with no handler is therefore silent data loss
/// rather than a compile error, so the link is asserted here instead of hoped for.
/// </summary>
/// <remarks>
/// A handler not found by this test is not dead code like a stray method: it is a message
/// the pump will read, publish into the void, and record as delivered.
/// </remarks>
public sealed class OutboxMessageTests
{
    private const string NotificationInterface = "MediatR.INotification";
    private const string HandlerInterface = "MediatR.INotificationHandler`1";
    private const string HookInterface = "Application.Common.Outbox.IOutboxAfterCommit";

    [Fact]
    public void Every_outbox_payload_has_a_handler()
    {
        using var definition = ModuleDependencyGraph.Read(
            ModuleDependencyGraph.Assemblies["Application"]
        );

        var types = definition.MainModule.GetTypes().ToList();

        var payloads = types
            .Where(IsPayload)
            .Select(type => type.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            payloads.Count > 0,
            "No outbox payloads found. The queue is inert: nothing writes it."
        );

        var handled = types
            .SelectMany(type => type.Interfaces)
            .OfType<InterfaceImplementation>()
            .Select(implementation => implementation.InterfaceType)
            .OfType<GenericInstanceType>()
            .Where(generic => generic.ElementType.FullName == HandlerInterface)
            .SelectMany(generic => generic.GenericArguments)
            .Select(argument => argument.FullName)
            .ToHashSet(StringComparer.Ordinal);

        var orphans = payloads.Where(payload => !handled.Contains(payload)).ToList();

        Assert.True(
            orphans.Count == 0,
            "The pump would mark these messages Processed and drop them — nothing handles them:\n  "
                + string.Join("\n  ", orphans)
                + "\nAdd an INotificationHandler for each payload, or stop writing it."
        );
    }

    private static bool IsPayload(TypeDefinition type) =>
        type.Interfaces.Any(implementation =>
            implementation.InterfaceType.FullName == NotificationInterface
        );

    /// <summary>
    /// Staging a push and forgetting to register the hook looks identical to working software
    /// until somebody notices they never get a notification, so the count of registered hooks is
    /// pinned to the number of hook classes that actually exist.
    /// </summary>
    [Fact]
    public void Every_after_commit_hook_is_registered()
    {
        using var definition = ModuleDependencyGraph.Read(
            ModuleDependencyGraph.Assemblies["Application"]
        );

        var declared = definition
            .MainModule.GetTypes()
            .Count(type =>
                type.Interfaces.Any(implementation =>
                    implementation.InterfaceType.FullName == HookInterface
                )
            );

        var services = new ServiceCollection();
        services.AddApplication();

        var registered = services.Count(descriptor =>
            descriptor.ServiceType == typeof(IOutboxAfterCommit)
        );

        Assert.Equal(declared, registered);
    }
}
