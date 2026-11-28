using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// Recognizes DependencyModules modules and module attributes by full name, so VerificationGlue.Tests
/// references nothing of DependencyModules. Each rule has two paths. The generator sees a module
/// declared in the test project as a class marked <c>[DependencyModule]</c> and its attribute as an
/// unresolved type, because the DependencyModules generator writes both the interface and the attribute.
/// <see cref="TestAnalyzer"/> sees that output, where the class implements <c>IDependencyModule</c> and
/// the attribute binds to an <c>IDependencyModuleProvider</c>.
/// </summary>
internal static class ModuleDiscovery
{
    private const string AttributeSuffix = "Attribute";

    /// <summary>True when <c>IDependencyModule</c> resolves, so the DependencyModules rules apply at all.</summary>
    public static bool HasModules(Compilation compilation) =>
        compilation.GetTypeByMetadataName(KnownTypes.IDependencyModule) is not null;

    /// <summary>True when the generated container can call <c>BuildServiceProvider()</c>.</summary>
    public static bool CanBuild(Compilation compilation) =>
        compilation.GetTypeByMetadataName(KnownTypes.ServiceCollectionContainerBuilderExtensions) is not null;

    /// <summary>True when <c>IModuleEnvironmentProvider</c> resolves, which DependencyModules.Runtime has from 1.7.0.</summary>
    public static bool HasEnvironments(Compilation compilation) =>
        compilation.GetTypeByMetadataName(KnownTypes.IModuleEnvironmentProvider) is not null;

    /// <summary>
    /// True when DependencyModules.Testing's <c>ModuleTestComposition</c> resolves, which it has from 1.8.0.
    /// Then the module container is built in the Testing mode, which applies the testing attributes and
    /// supports every scope.
    /// </summary>
    public static bool HasTesting(Compilation compilation) =>
        compilation.GetTypeByMetadataName(KnownTypes.ModuleTestComposition) is not null;

    /// <summary>True when DependencyModules.Testing is referenced but is older than 1.8.0, so its attributes are not applied (VGT0011).</summary>
    public static bool HasOldTesting(Compilation compilation) =>
        compilation.GetTypeByMetadataName(KnownTypes.TestExportAttribute) is not null && !HasTesting(compilation);

    /// <summary>
    /// True when <paramref name="attribute"/> loads a module:its type implements
    /// <c>IDependencyModuleProvider</c>, or it is unresolved and its name finds a module class at the usage.
    /// </summary>
    public static bool IsModuleAttribute(AttributeData attribute, Compilation compilation)
    {
        if (attribute.AttributeClass is { TypeKind: not TypeKind.Error } type)
        {
            return Implements(type, KnownTypes.IDependencyModuleProvider);
        }

        return attribute.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax syntax &&
            ModuleClass(syntax, compilation.GetSemanticModel(syntax.SyntaxTree)) is not null;
    }

    /// <summary>True when <paramref name="type"/> implements <c>IDependencyModule</c>, or is a class marked <c>[DependencyModule]</c>.</summary>
    public static bool IsModule(ITypeSymbol type) =>
        Implements(type, KnownTypes.IDependencyModule) ||
        (type is INamedTypeSymbol { TypeKind: TypeKind.Class } named && MarkedModule(named) is not null);

    /// <summary>
    /// True when one of <paramref name="attributes"/> is the attribute that DependencyModules writes for
    /// <paramref name="module"/>, so it supplies the module with its arguments.
    /// </summary>
    public static bool HasAttributeFor(INamedTypeSymbol module, IEnumerable<AttributeData> attributes, Compilation compilation)
    {
        var attributeName = FullName(module.ContainingNamespace, module.Name + AttributeSuffix);
        foreach (var attribute in attributes)
        {
            if (attribute.AttributeClass is { TypeKind: not TypeKind.Error } type)
            {
                if (type.ToDisplayString() == attributeName && Implements(type, KnownTypes.IDependencyModuleProvider))
                {
                    return true;
                }
            }
            else if (attribute.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax syntax &&
                SymbolEqualityComparer.Default.Equals(ModuleClass(syntax, compilation.GetSemanticModel(syntax.SyntaxTree)), module))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The module class that an unresolved <c>[X]</c> or <c>[XAttribute]</c> names: the one class <c>X</c>
    /// at the usage that is marked <c>[DependencyModule]</c> and whose <c>GenerateAttribute</c> is not
    /// <c>false</c>. Null for any other name.
    /// </summary>
    public static INamedTypeSymbol? ModuleClass(AttributeSyntax syntax, SemanticModel semanticModel) =>
        NamedTypes(syntax, semanticModel) is { Count: 1 } types && types[0] is { TypeKind: TypeKind.Class } type &&
        MarkedModule(type) is { } marker && GeneratesAttribute(marker)
            ? type
            : null;

    /// <summary>
    /// The types named as an unresolved attribute at its usage, with the <c>Attribute</c> suffix dropped
    /// and the qualifier bound through the semantic model. Empty for a generic or alias-qualified name.
    /// </summary>
    public static IReadOnlyList<INamedTypeSymbol> NamedTypes(AttributeSyntax syntax, SemanticModel semanticModel)
    {
        var (qualifier, simple) = syntax.Name switch
        {
            IdentifierNameSyntax identifier => ((NameSyntax?)null, identifier.Identifier.ValueText),
            QualifiedNameSyntax { Right: IdentifierNameSyntax right } qualified => (qualified.Left, right.Identifier.ValueText),
            _ => (null, ""),
        };

        var name = simple.Length > AttributeSuffix.Length && simple.EndsWith(AttributeSuffix, StringComparison.Ordinal)
            ? simple.Substring(0, simple.Length - AttributeSuffix.Length)
            : simple;
        if (name.Length == 0)
        {
            return [];
        }

        INamespaceOrTypeSymbol? container = null;
        if (qualifier is not null && (container = semanticModel.GetSymbolInfo(qualifier).Symbol as INamespaceOrTypeSymbol) is null)
        {
            return [];
        }

        return semanticModel.LookupNamespacesAndTypes(syntax.SpanStart, container, name)
            .OfType<INamedTypeSymbol>()
            .Where(type => type.TypeKind != TypeKind.Error)
            .ToList();
    }

    /// <summary>True when the positional arguments of <paramref name="syntax"/> fit a constructor of <paramref name="module"/>.</summary>
    public static bool FitsConstructor(AttributeSyntax syntax, INamedTypeSymbol module)
    {
        var positional = syntax.ArgumentList?.Arguments.Count(argument => argument.NameEquals is null) ?? 0;
        return module.InstanceConstructors.Any(constructor =>
            constructor.DeclaredAccessibility == Accessibility.Public &&
            positional <= constructor.Parameters.Length &&
            positional >= constructor.Parameters.Count(parameter => !parameter.IsOptional && !parameter.IsParams));
    }

    /// <summary>The name of the attribute DependencyModules writes for <paramref name="module"/>, in the module's namespace.</summary>
    public static string AttributeName(INamedTypeSymbol module) => module.Name + AttributeSuffix;

    private static AttributeData? MarkedModule(INamedTypeSymbol type) =>
        type.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.DependencyModuleAttribute);

    private static bool GeneratesAttribute(AttributeData marker) =>
        marker.NamedArguments.FirstOrDefault(pair => pair.Key == "GenerateAttribute").Value.Value is not false;

    private static bool Implements(ITypeSymbol type, string fullName) =>
        type.AllInterfaces.Any(candidate => candidate.ToDisplayString() == fullName);

    private static string FullName(INamespaceSymbol? ns, string name) =>
        ns is null || ns.IsGlobalNamespace ? name : ns.ToDisplayString() + "." + name;
}
