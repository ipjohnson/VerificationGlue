using System.Collections.Generic;
using System.Linq;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using VerificationGlue.Shared;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// Registers each <c>[VerifyTest]</c> method with <c>TestRegistry</c>, one file per test class, with the tests
/// that a concrete class inherits from its base classes in the file of that class. It writes one
/// invoker per skip condition type, and reports VGT0007 when the referenced <c>VerificationGlue</c> has another
/// version. It also reports VGT0013 for a skip condition type that another generator writes, which only this
/// generator cannot see. The other diagnostics come from <see cref="TestAnalyzer"/>, so no other model holds a location.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class TestGenerator : IIncrementalGenerator
{
    public const string TestsStep = "Tests";
    public const string InheritedStep = "InheritedTests";
    public const string ClassesStep = "Classes";
    public const string WritersStep = "ValueWriters";
    public const string TrackStep = "TrackCalls";

    /// <summary>The preprocessor symbol that turns the generated JSON writers off.</summary>
    public const string NoValueWritersSymbol = "VERIFICATIONGLUE_NO_VALUE_WRITERS";

    /// <summary>
    /// The build property <c>VerificationGlueRegistration</c>: <see cref="CompactRegistration"/> writes the compact
    /// shape for each class that <see cref="TestEmitter.CanEmitCompact"/> accepts. Any other value, or none, writes
    /// a <c>TestDescriptor</c> for each test.
    /// </summary>
    public const string RegistrationProperty = "build_property.VerificationGlueRegistration";

    public const string CompactRegistration = "Compact";

    private const string VerificationGlueAssembly = "VerificationGlue";
    private const string InformationalVersionAttribute = "System.Reflection.AssemblyInformationalVersionAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<string?> referencedVersion =
            context.CompilationProvider.Select(static (compilation, _) => ReferencedVerificationGlueVersion(compilation));

        context.RegisterSourceOutput(referencedVersion, static (output, version) =>
        {
            if (version is not null && version != GeneratorVersion.Current)
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.VersionMismatch, Location.None, version, GeneratorVersion.Current));
            }
        });

        var declared = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                KnownTypes.VerifyTestAttribute,
                static (node, _) => node is MethodDeclarationSyntax,
                static (syntax, _) => syntax.TargetSymbol is IMethodSymbol method && TestDiscovery.WhyNotRunnable(method) is null && TestDiscovery.RunsOnDeclaringClass(method)
                    ? Discover(syntax.TargetNode, [method], method.ContainingType, syntax.SemanticModel.Compilation)
                    : null)
            .Where(static entry => entry is not null)
            .Select(static (entry, _) => entry!)
            .WithTrackingName(TestsStep);

        // A class whose base list names a class with tests registers them under its own name. Two parts of a
        // partial class can both name the base, so the entries are made distinct.
        var inherited = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax { BaseList: not null } ||
                    (node is RecordDeclarationSyntax { BaseList: not null } record && !record.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword)),
                static (syntax, cancellationToken) =>
                    syntax.SemanticModel.GetDeclaredSymbol(syntax.Node, cancellationToken) is INamedTypeSymbol type
                        ? Discover(syntax.Node, TestDiscovery.Inherited(type, syntax.SemanticModel.Compilation), type, syntax.SemanticModel.Compilation)
                        : new DiscoveredTests(System.Array.Empty<TestEntry>(), System.Array.Empty<WriterModel>()))
            .WithTrackingName(InheritedStep);

        var tests = declared.SelectMany(static (found, _) => found.Tests).Collect()
            .Combine(inherited.SelectMany(static (found, _) => found.Tests).Collect())
            .SelectMany(static (pair, _) => pair.Left.Concat(pair.Right.Distinct()));

        var classes = tests.Collect()
            .SelectMany(static (entries, _) => entries
                .GroupBy(entry => entry.Class.MetadataName, System.StringComparer.Ordinal)
                .OrderBy(group => group.Key, System.StringComparer.Ordinal)
                .Select(group => new TestClassFile(group.First().Class, group.Select(entry => entry.Method).ToArray())))
            .WithTrackingName(ClassesStep);

        var compact = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue(RegistrationProperty, out var value) &&
            string.Equals(value.Trim(), CompactRegistration, System.StringComparison.OrdinalIgnoreCase));
        context.RegisterSourceOutput(classes.Combine(compact), static (output, pair) =>
            output.AddSource(
                TestEmitter.HintName(pair.Left.Class),
                pair.Right && TestEmitter.CanEmitCompact(pair.Left) ? TestEmitter.EmitCompact(pair.Left) : TestEmitter.Emit(pair.Left)));

        context.RegisterSourceOutput(classes, static (output, file) =>
        {
            if (file.Class.State is { } state)
            {
                output.AddSource(ClassStateEmitter.HintName(file.Class), ClassStateEmitter.Emit(state));
            }
        });

        var skipInvokers = tests.Collect()
            .SelectMany(static (entries, _) => entries
                .SelectMany(entry => entry.Method.Skips)
                .Where(use => use.Condition is not null)
                .GroupBy(use => use.Condition!.Type, System.StringComparer.Ordinal)
                .OrderBy(group => group.Key, System.StringComparer.Ordinal)
                .Select(group => new SkipInvokerFile(group.First().Condition!, group.Any(use => !use.Negate), group.Any(use => use.Negate))));
        context.RegisterSourceOutput(skipInvokers, static (output, file) =>
            output.AddSource(SkipConditionEmitter.HintName(file.Condition), SkipConditionEmitter.Emit(file)));

        // TestAnalyzer sees the output of every generator, so only the generator can report a condition
        // type that another generator writes.
        var unresolvedSkips = tests
            .SelectMany(static (entry, _) => entry.Method.Skips.Where(use => use.ReportAt is not null))
            .Collect()
            .Select(static (uses, _) => (EquatableArray<SkipUseModel>)uses.Distinct().ToArray());
        context.RegisterSourceOutput(unresolvedSkips, static (output, uses) =>
        {
            foreach (var use in uses)
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.SkipConditionMismatch, use.ReportAt!.ToLocation(), use.Name, use.Error));
            }
        });

        var userWriters = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                ValueWriterDiscovery.ValueWriterAttribute,
                static (node, _) => node is ClassDeclarationSyntax,
                static (syntax, _) => syntax.TargetSymbol is INamedTypeSymbol type ? ValueWriterDiscovery.UserWriter(type, syntax.SemanticModel.Compilation) : null)
            .Where(static writer => writer is not null)
            .Select(static (writer, _) => writer!)
            .Collect();

        // Finding the Track calls is the one place the generator looks at each call. It writes nothing for the call.
        var tracked = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is InvocationExpressionSyntax invocation && ValueWriterDiscovery.IsTrackCall(invocation),
                static (syntax, cancellationToken) => syntax.Node.SyntaxTree.Options.PreprocessorSymbolNames.Contains(NoValueWritersSymbol)
                    ? (EquatableArray<WriterModel>)System.Array.Empty<WriterModel>()
                    : ValueWriterDiscovery.ForTrack((InvocationExpressionSyntax)syntax.Node, syntax.SemanticModel, cancellationToken))
            .WithTrackingName(TrackStep);

        var writers = declared.SelectMany(static (found, _) => found.Writers).Collect()
            .Combine(inherited.SelectMany(static (found, _) => found.Writers).Collect())
            .Combine(tracked.SelectMany(static (found, _) => found).Collect())
            .Select(static (pair, _) => (EquatableArray<WriterModel>)pair.Left.Left.Concat(pair.Left.Right).Concat(pair.Right)
                .GroupBy(writer => writer.Key, System.StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(writer => writer.Key, System.StringComparer.Ordinal)
                .ToArray())
            .Combine(userWriters)
            .WithTrackingName(WritersStep);
        context.RegisterSourceOutput(writers, static (output, pair) =>
        {
            if (pair.Left.Count > 0 || pair.Right.Length > 0)
            {
                output.AddSource(ValueWriterEmitter.HintName, ValueWriterEmitter.Emit(pair.Left, pair.Right.Distinct().ToArray()));
            }
        });

        var assemblyAttributes = context.CompilationProvider
            .Combine(tests.Collect().Select(static (entries, _) => entries.Select(entry => entry.ConstructsUnresolved).DefaultIfEmpty().Max()))
            .Select(static (pair, _) => AttributeMaterializer.Materialize(pair.Left.Assembly.GetAttributes(), pair.Left, pair.Right));

        var usesModules = tests.Collect()
            .Select(static (entries, _) => entries.Any(entry => entry.Method.Container?.Kind == ContainerKind.Modules));
        var mode = context.CompilationProvider
            .Select(static (compilation, _) => (Environments: ModuleDiscovery.HasEnvironments(compilation), Testing: ModuleDiscovery.HasTesting(compilation)));
        context.RegisterSourceOutput(usesModules.Combine(mode), static (output, pair) =>
        {
            if (pair.Left)
            {
                output.AddSource(
                    TestEmitter.DependencyModulesHintName,
                    pair.Right.Testing ? TestEmitter.EmitDependencyModulesTesting() : TestEmitter.EmitDependencyModules(pair.Right.Environments));
            }
        });

        context.RegisterSourceOutput(
            assemblyAttributes.Combine(tests.Collect().Select(static (entries, _) => entries.Length > 0)),
            static (output, pair) =>
            {
                if (pair.Right)
                {
                    output.AddSource(TestEmitter.AssemblyAttributesHintName, TestEmitter.EmitAssemblyAttributes(pair.Left));
                }
            });
    }

    /// <summary>The registrations of <paramref name="methods"/> on <paramref name="type"/>, with the writers of each closed form.</summary>
    private static DiscoveredTests Discover(SyntaxNode node, IReadOnlyList<IMethodSymbol> methods, INamedTypeSymbol type, Compilation compilation)
    {
        var forms = methods.SelectMany(method => TestDiscovery.BuildAll(method, type, compilation)).ToArray();
        return new DiscoveredTests(
            forms.Select(form => form.Entry).ToArray(),
            forms.SelectMany(form => WritersFor(node, form.Method, type, compilation)).ToArray());
    }

    /// <summary>
    /// The writers for one test. A build that defines <see cref="NoValueWritersSymbol"/> gets none, so
    /// test/ColdBuild can time the same sources without them.
    /// </summary>
    private static EquatableArray<WriterModel> WritersFor(SyntaxNode node, IMethodSymbol method, INamedTypeSymbol type, Compilation compilation) =>
        node.SyntaxTree.Options.PreprocessorSymbolNames.Contains(NoValueWritersSymbol)
            ? System.Array.Empty<WriterModel>()
            : ValueWriterDiscovery.ForTest(method, type, compilation);

    internal static string? ReferencedVerificationGlueVersion(Compilation compilation)
    {
        foreach (IAssemblySymbol assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            if (assembly.Identity.Name != VerificationGlueAssembly)
            {
                continue;
            }

            foreach (AttributeData attribute in assembly.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() == InformationalVersionAttribute &&
                    attribute.ConstructorArguments.Length == 1 &&
                    attribute.ConstructorArguments[0].Value is string informational)
                {
                    return GeneratorVersion.Normalize(informational);
                }
            }

            return assembly.Identity.Version.ToString();
        }

        return null;
    }
}
