using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Generator;

/// <summary>
/// A <c>VerifySyntax</c> call gets no interceptor: the library method reports the text, file and line
/// that the compiler passes it. For a <c>VerifyEquivalent</c> or <c>CheckEquivalent</c> call, a module
/// initializer registers a comparer for its pair of types that reads the options at run time, and the
/// library method finds it by type. A direct call of a <c>[VerifyHelper]</c> method gets an interceptor
/// that adds the call's line to failures inside it.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class VerificationGlueGenerator : IIncrementalGenerator
{
    public const string CallsStep = "Calls";
    public const string HelperNamesStep = "HelperNames";
    public const string HelpersStep = "Helpers";
    public const string RegistrationsStep = "Registrations";
    public const string ProjectDirectoryProperty = "build_property.ProjectDir";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var projectDirectory = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue(ProjectDirectoryProperty, out var value) ? value : "");

        var registrations = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => VerifyCalls.IsEquivalentCandidate(node), static (syntax, token) => ToRegistration(syntax, token))
            .Where(static registration => registration is not null)
            .WithTrackingName(CallsStep)
            .Collect()
            .Select(static (all, _) => RegistrationEmitter.Merge(all))
            .WithTrackingName(RegistrationsStep);
        context.RegisterSourceOutput(registrations, static (output, all) =>
        {
            if (RegistrationEmitter.Emit(all) is { } text)
            {
                output.AddSource(RegistrationEmitter.HintName, text);
            }
        });

        var helperNames = context.SyntaxProvider
            .ForAttributeWithMetadataName(VerifyHelpers.AttributeMetadataName, static (_, _) => true, static (attribute, _) => attribute.TargetSymbol.Name)
            .Collect()
            .Combine(context.CompilationProvider.Select(static (compilation, _) => VerifyHelpers.ReferencedNames(compilation)))
            .Select(static (pair, _) => new EquatableArray<string>(pair.Left.Concat(pair.Right).Distinct().OrderBy(name => name, StringComparer.Ordinal).ToArray()))
            .WithTrackingName(HelperNamesStep);

        var helpers = context.CompilationProvider
            .Combine(helperNames)
            .SelectMany(static (pair, token) => HelperCalls(pair.Left, pair.Right, token))
            .WithTrackingName(HelpersStep);

        var helperFiles = helpers.Collect().Combine(projectDirectory).SelectMany(static (pair, _) =>
            pair.Left
                .GroupBy(call => call.FilePath)
                .Select(group => new FileHelperCalls(
                    group.Key,
                    pair.Right,
                    new EquatableArray<HelperCall>(group.OrderBy(call => call.Line).ThenBy(call => call.Column).ToArray()))));

        context.RegisterSourceOutput(helperFiles, static (output, file) =>
            output.AddSource(GeneratedFiles.HintName(file.FilePath, HelperEmitter.FileSuffix), HelperEmitter.Interceptors(file)));
    }

    /// <summary>The comparer to register for the pair of types of a <c>VerifyEquivalent</c> or <c>CheckEquivalent</c> call, or null.</summary>
    private static Registration? ToRegistration(GeneratorSyntaxContext syntax, CancellationToken token) =>
        syntax.SemanticModel.GetSymbolInfo((InvocationExpressionSyntax)syntax.Node, token).Symbol is IMethodSymbol method &&
        VerifyCalls.KindOf(method) is { } kind &&
        VerifyCalls.IsEquivalent(kind)
            ? EquivalenceBuilder.Registration(method, syntax.SemanticModel.Compilation)
            : null;

    /// <summary>
    /// The calls of <c>[VerifyHelper]</c> methods that get an interceptor. Only a call written with one of
    /// <paramref name="names"/> is bound, because binding every call of a large test project takes seconds.
    /// </summary>
    private static ImmutableArray<HelperCall> HelperCalls(Compilation compilation, EquatableArray<string> names, CancellationToken token)
    {
        if (names.Count == 0)
        {
            return ImmutableArray<HelperCall>.Empty;
        }

        var named = new HashSet<string>(names, StringComparer.Ordinal);
        var calls = ImmutableArray.CreateBuilder<HelperCall>();
        foreach (var tree in compilation.SyntaxTrees)
        {
            SemanticModel? model = null;
            foreach (var invocation in VerifyHelpers.Candidates(tree, named, token))
            {
                model ??= compilation.GetSemanticModel(tree);
                if (ToHelperCall(invocation, model, token) is { } call)
                {
                    calls.Add(call);
                }
            }
        }

        return calls.ToImmutable();
    }

    private static HelperCall? ToHelperCall(InvocationExpressionSyntax invocation, SemanticModel model, CancellationToken token)
    {
        if (model.GetSymbolInfo(invocation, token).Symbol is not IMethodSymbol target ||
            !VerifyHelpers.IsHelper(target) ||
            VerifyHelpers.WhyNotIntercepted(target, invocation, model.Compilation, out var access) is not null ||
            model.GetInterceptableLocation(invocation, token) is not { } location)
        {
            return null;
        }

        var declared = VerifyHelpers.Unreduced(target);
        var kind = target.ReducedFrom is not null ? HelperKind.Extension : target.IsStatic ? HelperKind.Static : HelperKind.Instance;
        var span = invocation.GetLocation().GetLineSpan();
        var mapped = invocation.GetLocation().GetMappedLineSpan();
        return new HelperCall(
            invocation.SyntaxTree.FilePath,
            span.StartLinePosition.Line + 1,
            span.StartLinePosition.Character + 1,
            location.Version,
            location.Data,
            kind,
            declared.ContainingType.ToDisplayString(TypeNames.Format),
            declared.Name,
            declared.ReturnsVoid ? null : declared.ReturnType.ToDisplayString(TypeNames.Format),
            new EquatableArray<Parameter>(declared.Parameters.Select(parameter => new Parameter(
                parameter.Type.ToDisplayString(TypeNames.Format),
                parameter.Name,
                parameter.RefKind switch
                {
                    RefKind.Ref => "ref",
                    RefKind.Out => "out",
                    RefKind.In => "in",
                    RefKind.RefReadOnlyParameter => "ref readonly",
                    _ => "",
                })).ToArray()),
            declared.IsGenericMethod ? "<" + string.Join(", ", declared.TypeArguments.Select(type => type.ToDisplayString(TypeNames.Format))) + ">" : "",
            mapped.Path,
            mapped.StartLinePosition.Line + 1,
            access);
    }
}

internal static class TypeNames
{
    public static readonly SymbolDisplayFormat Format = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);
}
