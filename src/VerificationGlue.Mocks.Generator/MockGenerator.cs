using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using VerificationGlue.Shared;

namespace VerificationGlue.Mocks.Generator;

/// <summary>
/// Generates a mock class for each type named in <c>Mock.Of&lt;T&gt;()</c>, <c>[Mock]</c> or
/// <c>[assembly: GenerateMock(typeof(T))]</c>, for each set of interfaces named in
/// <c>Mock.Of&lt;T1, T2&gt;()</c> or <c>Mock.Of&lt;T1, T2, T3&gt;()</c>, and for the recursive mocks their members return up to
/// <c>VerificationGlueMocksRecursionDepth</c>, a module initializer that registers them, and one
/// file of <c>Arg</c> interceptors per source file. With DependencyModules.Testing it also writes
/// <c>VerificationGlueMockSupportAttribute</c> (<see cref="MockSupportEmitter"/>). Diagnostics come from <see cref="MockAnalyzer"/>,
/// so no model here holds a location.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class MockGenerator : IIncrementalGenerator
{
    public const string DiscoveryStep = "Discovery";
    public const string MocksStep = "Mocks";
    public const string RegistryStep = "Registry";
    public const string ArgSitesStep = "ArgSites";
    public const string ArgFilesStep = "ArgFiles";
    public const string MockSupportStep = "MockSupport";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var calls = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => MockDiscovery.IsMockOfSyntax(node), static (syntax, token) => FromCall(syntax, token))
            .SelectMany(static (models, _) => models)
            .WithTrackingName(DiscoveryStep);

        var attributed = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                MockDiscovery.MockAttribute,
                static (node, _) => node is ParameterSyntax or PropertyDeclarationSyntax or VariableDeclaratorSyntax,
                static (syntax, _) => Build(MockDiscovery.TypeOfTarget(syntax.TargetSymbol), syntax.SemanticModel.Compilation))
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .WithTrackingName(DiscoveryStep);

        var dependencyModulesAttributed = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                MockDiscovery.DependencyModulesMockAttribute,
                static (node, _) => node is ParameterSyntax or PropertyDeclarationSyntax or VariableDeclaratorSyntax,
                static (syntax, _) => Build(MockDiscovery.TypeOfTarget(syntax.TargetSymbol), syntax.SemanticModel.Compilation))
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .WithTrackingName(DiscoveryStep);

        var hostAttributeNames = context.AnalyzerConfigOptionsProvider
            .Select(static (options, _) => MockDiscovery.ReadMockAttributes(options.GlobalOptions));

        var hostAttributed = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => MockDiscovery.IsAttributeOnMockTarget(node), static (syntax, token) => HostAttribute.From(syntax, token))
            .Where(static attribute => attribute is not null)
            .Combine(hostAttributeNames)
            .Where(static pair => pair.Right.Contains(pair.Left!.Name))
            .Select(static (pair, _) => Build(pair.Left!.TargetType, pair.Left.Compilation))
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .WithTrackingName(DiscoveryStep);

        var assembly = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                MockDiscovery.GenerateMockAttribute,
                static (node, _) => node is CompilationUnitSyntax,
                static (syntax, _) => FromAssemblyAttributes(syntax))
            .SelectMany(static (models, _) => models)
            .WithTrackingName(DiscoveryStep);

        var depth = context.AnalyzerConfigOptionsProvider
            .Select(static (options, _) => RecursiveMocks.ReadDepth(options.GlobalOptions));

        var mocks = calls.Collect()
            .Combine(attributed.Collect()
                .Combine(dependencyModulesAttributed.Collect())
                .Combine(hostAttributed.Collect())
                .Select(static (pair, _) => pair.Left.Left.AddRange(pair.Left.Right).AddRange(pair.Right)))
            .Combine(assembly.Collect())
            .Combine(depth)
            .Combine(context.CompilationProvider)
            .SelectMany(static (all, _) => WithRecursive(
                all.Left.Left.Left.Left.Concat(all.Left.Left.Left.Right).Concat(all.Left.Left.Right),
                all.Left.Right,
                all.Right))
            .WithTrackingName(MocksStep);

        context.RegisterSourceOutput(mocks, static (output, model) => output.AddSource(model.MockName + ".g.cs", MockEmitter.Emit(model)));

        var registry = mocks
            .Select(static (model, _) => new RegistryEntry(model.Type, model.MockName, model.ExternAliases, model.IsObsolete, model.IsClass, model.IsDelegate, model.OtherTypes))
            .Collect()
            .Select(static (entries, _) => new EquatableArray<RegistryEntry>(entries.ToArray()))
            .WithTrackingName(RegistryStep);

        context.RegisterSourceOutput(registry, static (output, entries) =>
        {
            if (entries.Count > 0)
            {
                output.AddSource(RegistryEmitter.HintName, RegistryEmitter.Emit(entries));
            }
        });

        var argSites = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => MockDiscovery.IsArgSyntax(node), static (syntax, token) => FromArg(syntax, token))
            .Where(static site => site is not null)
            .Select(static (site, _) => site!.Value)
            .WithTrackingName(ArgSitesStep);

        var argFiles = argSites.Collect()
            .SelectMany(static (sites, _) => sites
                .GroupBy(site => site.Path)
                .OrderBy(group => group.Key, System.StringComparer.Ordinal)
                .Select(group => new ArgFile(group.Key, group.Select(site => site.Site).OrderBy(site => site.Position).ToArray())))
            .WithTrackingName(ArgFilesStep);

        context.RegisterSourceOutput(argFiles, static (output, file) =>
            output.AddSource(ArgInterceptorEmitter.HintName(file.FilePath), ArgInterceptorEmitter.Emit(file)));

        var mockSupport = context.CompilationProvider
            .Select(static (compilation, _) => MockSupportEmitter.ShouldEmit(compilation))
            .WithTrackingName(MockSupportStep);

        context.RegisterSourceOutput(mockSupport, static (output, emit) =>
        {
            if (emit)
            {
                output.AddSource(MockSupportEmitter.HintName, MockSupportEmitter.Source);
            }
        });
    }

    /// <summary>
    /// The mock a <c>Mock.Of&lt;T&gt;()</c> call names. For <c>Mock.Of&lt;T1, T2&gt;()</c>, the mock of
    /// each type alone, whose typed surface the mock of all of them shares, and then that mock.
    /// </summary>
    private static EquatableArray<MockModel> FromCall(GeneratorSyntaxContext syntax, CancellationToken token)
    {
        if (syntax.SemanticModel.GetSymbolInfo(syntax.Node, token).Symbol is not IMethodSymbol method)
        {
            return default;
        }

        var compilation = syntax.SemanticModel.Compilation;
        if (MockDiscovery.IsMockOf(method))
        {
            return Build(method.TypeArguments[0], compilation) is { } model ? new[] { model } : default;
        }

        if (!MockDiscovery.IsMockOfSeveral(method))
        {
            return default;
        }

        var types = method.TypeArguments.Select(MockDiscovery.Closed).ToArray();
        if (types.Any(type => type is null))
        {
            return default;
        }

        var models = types.Select(type => MockModelBuilder.Build(type!, compilation)).ToList();
        models.Add(MockModelBuilder.BuildCombined(types!, compilation));
        return models.ToArray();
    }

    /// <summary>
    /// An attribute on a parameter, property or field, before the generator knows whether its name is
    /// in the <c>VerificationGlueMockAttribute</c> items. <c>[Mock]</c> itself is left to its own step.
    /// </summary>
    private sealed class HostAttribute(string name, ITypeSymbol targetType, Compilation compilation)
    {
        public string Name { get; } = name;

        public ITypeSymbol TargetType { get; } = targetType;

        public Compilation Compilation { get; } = compilation;

        public static HostAttribute? From(GeneratorSyntaxContext syntax, CancellationToken token)
        {
            var attribute = (AttributeSyntax)syntax.Node;
            if (syntax.SemanticModel.GetSymbolInfo(attribute, token).Symbol is not IMethodSymbol { ContainingType: { } attributeType })
            {
                return null;
            }

            var name = attributeType.ToDisplayString();
            return !MockAttributeNames.IsMockAttribute(name) &&
                MockDiscovery.TypeOfTarget(MockDiscovery.TargetOf(attribute, syntax.SemanticModel, token)) is { } type
                ? new HostAttribute(name, type, syntax.SemanticModel.Compilation)
                : null;
        }
    }

    private static EquatableArray<MockModel> FromAssemblyAttributes(GeneratorAttributeSyntaxContext syntax)
    {
        var models = new List<MockModel>();
        foreach (var attribute in syntax.Attributes)
        {
            if (attribute.ConstructorArguments.Length == 1 &&
                attribute.ConstructorArguments[0].Value is ITypeSymbol type &&
                Build(type, syntax.SemanticModel.Compilation) is { } model)
            {
                models.Add(model);
            }
        }

        return models.ToArray();
    }

    private static MockModel? Build(ITypeSymbol? type, Compilation compilation) =>
        MockDiscovery.Closed(type) is { } closed ? MockModelBuilder.Build(closed, compilation) : null;

    /// <summary>
    /// One model per mock class, for the discovered types and the recursive mocks their members
    /// return, in name order. Refused types are left out, and the analyzer reports them.
    /// </summary>
    private static ImmutableArray<MockModel> WithRecursive(IEnumerable<MockModel> roots, int depth, Compilation compilation)
    {
        var walk = RecursiveMocks.Walk(roots, depth, compilation);
        return walk.Nodes
            .Select(walk.Finish)
            .OrderBy(model => model.MockName, System.StringComparer.Ordinal)
            .ToImmutableArray();
    }

    private static (string Path, ArgSite Site)? FromArg(GeneratorSyntaxContext syntax, CancellationToken token)
    {
        var invocation = (InvocationExpressionSyntax)syntax.Node;
        if (syntax.SemanticModel.GetSymbolInfo(invocation, token).Symbol is not IMethodSymbol method ||
            MockDiscovery.ArgKindOf(method) is not { } kind ||
            syntax.SemanticModel.GetOperation(invocation.Parent!, token) is not IArgumentOperation { Parameter: { } parameter } ||
            !MockDiscovery.IsMockableMember(parameter.ContainingSymbol) ||
            syntax.SemanticModel.GetInterceptableLocation(invocation, token) is not { } location)
        {
            return null;
        }

        return (invocation.SyntaxTree.FilePath, new ArgSite(invocation.SpanStart, kind, parameter.Ordinal, location.Version, location.Data));
    }
}
