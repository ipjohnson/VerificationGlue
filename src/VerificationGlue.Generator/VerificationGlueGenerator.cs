using System.Linq;
using System.Threading;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Generator;

/// <summary>
/// A <c>VerifySyntax</c> call such as <c>Throws</c> gets no interceptor: the library method reports the text, file and line that the compiler passes it. A <c>VerifyEquivalent</c> or
/// <c>CheckEquivalent</c> call gets an interceptor that calls the comparer written for its type, and a
/// module initializer registers a comparer for its pair of types that reads the options at run time. A
/// direct call of a <c>[VerifyHelper]</c> method gets an interceptor that adds the call's line to
/// failures inside it.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class VerificationGlueGenerator : IIncrementalGenerator
{
    public const string CallsStep = "Calls";
    public const string HelpersStep = "Helpers";
    public const string RegistrationsStep = "Registrations";
    public const string ProjectDirectoryProperty = "build_property.ProjectDir";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var projectDirectory = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue(ProjectDirectoryProperty, out var value) ? value : "");

        var calls = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => VerifyCalls.IsEquivalentCandidate(node), static (syntax, token) => ToCall(syntax, token))
            .Where(static call => call is not null)
            .Select(static (call, _) => call!)
            .WithTrackingName(CallsStep);

        var intercepted = calls.Where(static call => call.Intercepted);
        var equivalence = intercepted
            .Select(static (call, _) => call.Equivalence)
            .Collect();
        context.RegisterSourceOutput(equivalence, static (output, models) =>
        {
            if (EquivalenceEmitter.Emit(models) is { } text)
            {
                output.AddSource(EquivalenceEmitter.HintName, text);
            }
        });

        var registrations = calls
            .Select(static (call, _) => call.Registration)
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

        var files = intercepted.Collect().Combine(projectDirectory).SelectMany(static (pair, _) =>
            pair.Left
                .GroupBy(call => call.FilePath)
                .Select(group => new FileCalls(
                    group.Key,
                    pair.Right,
                    new EquatableArray<CallModel>(group.OrderBy(call => call.Line).ThenBy(call => call.Column).ToArray()))));

        context.RegisterSourceOutput(files, static (output, file) =>
            output.AddSource(GeneratedFiles.HintName(file.FilePath, "Interceptors.g.cs"), EquivalenceEmitter.Interceptors(file)));

        var helpers = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => node is InvocationExpressionSyntax, static (syntax, token) => ToHelperCall(syntax, token))
            .Where(static call => call is not null)
            .Select(static (call, _) => call!)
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

    private static CallModel? ToCall(GeneratorSyntaxContext syntax, CancellationToken token)
    {
        var invocation = (InvocationExpressionSyntax)syntax.Node;
        if (syntax.SemanticModel.GetSymbolInfo(invocation, token).Symbol is not IMethodSymbol method ||
            VerifyCalls.KindOf(method) is not { } kind ||
            !VerifyCalls.IsEquivalent(kind))
        {
            return null;
        }

        var location = VerifyCalls.PassesLocation(invocation, method) ? null : syntax.SemanticModel.GetInterceptableLocation(invocation, token);
        var registration = EquivalenceBuilder.Registration(method, syntax.SemanticModel.Compilation);
        if (location is null && registration is null)
        {
            return null;
        }

        var span = invocation.GetLocation().GetLineSpan();
        var equivalence = EquivalenceBuilder.Build(method, syntax.SemanticModel.Compilation, VerifyCalls.Options(invocation, method), syntax.SemanticModel);
        var mapped = invocation.GetLocation().GetMappedLineSpan();
        return new CallModel(
            invocation.SyntaxTree.FilePath,
            span.StartLinePosition.Line + 1,
            span.StartLinePosition.Character + 1,
            mapped.Path,
            mapped.StartLinePosition.Line + 1,
            location?.Version ?? 0,
            location?.Data ?? "",
            kind,
            equivalence,
            registration,
            location is not null);
    }

    private static HelperCall? ToHelperCall(GeneratorSyntaxContext syntax, CancellationToken token)
    {
        var invocation = (InvocationExpressionSyntax)syntax.Node;
        if (syntax.SemanticModel.GetSymbolInfo(invocation, token).Symbol is not IMethodSymbol target ||
            !VerifyHelpers.IsHelper(target) ||
            VerifyHelpers.WhyNotIntercepted(target, invocation, syntax.SemanticModel.Compilation, out var access) is not null ||
            syntax.SemanticModel.GetInterceptableLocation(invocation, token) is not { } location)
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
