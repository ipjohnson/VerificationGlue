using Microsoft.CodeAnalysis;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// How a test's container is wired, which <see cref="TestDiscovery.Container"/> decides for the generator
/// and the analyzer. <see cref="Kind"/> is null when the test has no container or it cannot be wired, and
/// then <see cref="Problem"/> and <see cref="Reason"/> say why. <see cref="Type"/> is the bootstrap, or
/// the module that the container creates with <c>new T()</c>. <see cref="Attribute"/> is the
/// <c>[Container&lt;T&gt;]</c> that decided, or null when a recognizer did.
/// </summary>
internal sealed record ContainerDecision(
    ContainerKind? Kind,
    ITypeSymbol? Type,
    bool IsExplicit,
    bool SupportsChildOverrides,
    AttributeData? Attribute,
    DiagnosticDescriptor? Problem,
    string? Reason)
{
    public static ContainerDecision None { get; } = new(null, null, false, false, null, null, null);

    public static ContainerDecision Bootstrap(INamedTypeSymbol type, bool isExplicit, bool supportsChildOverrides, AttributeData attribute) =>
        new(ContainerKind.Bootstrap, type, isExplicit, supportsChildOverrides, attribute, null, null);

    public static ContainerDecision Modules(INamedTypeSymbol? module, AttributeData? attribute = null) =>
        new(ContainerKind.Modules, module, false, false, attribute, null, null);

    public static ContainerDecision Unwired(string reason, AttributeData? attribute) =>
        new(null, null, false, false, attribute, Diagnostics.ContainerNotWired, reason);

    public static ContainerDecision Ambiguous(string reason, AttributeData? attribute = null) =>
        new(null, null, false, false, attribute, Diagnostics.ContainerWiredTwice, reason);
}
