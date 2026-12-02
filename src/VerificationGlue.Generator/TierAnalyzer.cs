using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using VerificationGlue.Shared;

namespace VerificationGlue.Generator;

/// <summary>
/// Reports each <c>Verify</c> or <c>Check</c> call whose failure message will not list the value of
/// each part, when <c>VerificationGlueTierSeverity</c> turns it on.
/// </summary>
/// <remarks>
/// A call lists values when tier 3 rewrites its statement in a method whose copy runs, or when it is
/// a <c>Verify(() =&gt; ...)</c> or <c>Check(() =&gt; ...)</c> outside such a copy whose generated check
/// <see cref="LambdaBuilder"/> writes. Other calls, such as <c>Throws</c> or <c>Is</c>, give the same
/// message at every tier and are not reported.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TierAnalyzer : DiagnosticAnalyzer
{
    public const string SeverityProperty = "build_property.VerificationGlueTierSeverity";

    /// <summary>The property of a VG0013 diagnostic whose condition <c>LambdaCodeFix</c> can write as a lambda.</summary>
    public const string LambdaFixProperty = "LambdaFix";

    private static readonly ImmutableDictionary<string, string?> LambdaFix = ImmutableDictionary<string, string?>.Empty.Add(LambdaFixProperty, "true");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Diagnostics.NoValues);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var options = start.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
            if (Severity(options) is not { } severity)
            {
                return;
            }

            var rewrite = VerifyRewriteRules.IsEnabled(options);
            start.RegisterOperationAction(operation => AnalyzeInvocation(operation, severity, rewrite), OperationKind.Invocation);
        });
    }

    /// <summary>The severity that <c>VerificationGlueTierSeverity</c> sets, or null for <c>none</c>, an unset property or any other value.</summary>
    public static DiagnosticSeverity? Severity(AnalyzerConfigOptions options)
    {
        options.TryGetValue(SeverityProperty, out var value);
        return value?.Trim().ToLowerInvariant() switch
        {
            "info" => DiagnosticSeverity.Info,
            "warning" => DiagnosticSeverity.Warning,
            "error" => DiagnosticSeverity.Error,
            _ => null,
        };
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, DiagnosticSeverity severity, bool rewrite)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (Find(invocation, rewrite, context.CancellationToken) is not { } finding)
        {
            return;
        }

        var call = (InvocationExpressionSyntax)invocation.Syntax;
        context.ReportDiagnostic(Diagnostic.Create(
            Diagnostics.NoValues,
            ((SyntaxNode?)VerifyCalls.Argument(call, VerifyCalls.ConditionParameter) ?? call).GetLocation(),
            severity,
            additionalLocations: null,
            properties: finding.LambdaFix ? LambdaFix : null,
            invocation.TargetMethod.Name,
            finding.Reason));
    }

    /// <summary>
    /// Why a <c>Verify</c> or <c>Check</c> call will not list values on failure, or null when it will
    /// or when the call is of another kind.
    /// </summary>
    internal static Finding? Find(IInvocationOperation invocation, bool rewrite, CancellationToken token)
    {
        if (invocation.Syntax is not InvocationExpressionSyntax call ||
            invocation.SemanticModel is not { } model ||
            VerifyCalls.KindOf(invocation.TargetMethod) is not ({ } kind and (CallKind.Verify or CallKind.VerifyWithMessage or CallKind.Check or CallKind.VerifyLambda or CallKind.CheckLambda)))
        {
            return null;
        }

        var declaration = call.FirstAncestorOrSelf<MethodDeclarationSyntax>();
        var body = (SyntaxNode?)declaration?.Body ?? declaration?.ExpressionBody;
        var method = declaration is null ? null : model.GetDeclaredSymbol(declaration, token);
        var runner = method is null ? null : TestAttribute(method);
        if (method is not null && body is not null && runner is null && rewrite && VerifyRewriteRules.WillRewrite(method))
        {
            return CopyBuilder.Tier3Statement(call, kind, body, method, out _) is null ? new Finding(StatementReason(call, kind, body), false) : null;
        }

        if (kind is CallKind.VerifyLambda or CallKind.CheckLambda)
        {
            return LambdaBuilder.WhyNoCheck(call, kind, model, token) is { } why
                ? new Finding($"The lambda check falls back to tier 2, because {why}", false)
                : null;
        }

        var condition = invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == VerifyCalls.ConditionParameter)?.Value;
        var scope = (SyntaxNode?)call.FirstAncestorOrSelf<MemberDeclarationSyntax>(member => member is not GlobalStatementSyntax) ?? call.SyntaxTree.GetRoot(token);
        var loss = condition is null ? null : LambdaAnalyzer.Loss(condition, scope, call.Span.End, model, token);
        var fix = loss is null && LambdaAnalyzer.LambdaCondition(invocation) is not null;

        string reason;
        if (runner is not null)
        {
            reason = loss is not null
                ? $"The call cannot get values, because {loss}"
                : $"The test framework of [{runner}] runs '{method!.Name}' itself, not a tier 3 copy";
        }
        else if (!rewrite)
        {
            reason = "Tier 3 is turned off, because VerificationGlueRewrite is false";
        }
        else if (method is null || body is null)
        {
            reason = "Tier 3 rewrites only methods, and this call is not in one";
        }
        else
        {
            reason = MethodReason(method, declaration!);
        }

        return new Finding(reason, fix);
    }

    /// <summary>
    /// The name of a test-framework attribute on the method, such as <c>Fact</c>. The framework calls
    /// the original method, so its checks never run in a tier 3 copy. <c>[Verify]</c> and attributes
    /// marked <c>[VerifyRewrite]</c>, whose runner calls the copy, do not count.
    /// </summary>
    private static string? TestAttribute(IMethodSymbol method)
    {
        foreach (var attribute in method.GetAttributes())
        {
            if (LambdaAnalyzer.IsTestAttribute(attribute.AttributeClass, out var name) && name != "Verify" &&
                !VerifyRewriteRules.IsRunnerAttribute(attribute.AttributeClass))
            {
                return name;
            }
        }

        return null;
    }

    /// <summary>Why tier 3 writes no copy of a method, in the cases that RewriteAnalyzer names.</summary>
    private static string MethodReason(IMethodSymbol method, MethodDeclarationSyntax declaration)
    {
        if (!VerifyRewriteRules.HasRewriteAttribute(method, out _))
        {
            return $"'{method.Name}' is not rewritten, because it has no [Verify] attribute";
        }

        foreach (var type in declaration.Ancestors().OfType<TypeDeclarationSyntax>())
        {
            if (!type.Modifiers.Any(SyntaxKind.PartialKeyword))
            {
                return $"'{method.Name}' is not rewritten, because '{type.Identifier.ValueText}' is not partial";
            }
        }

        if (VerifyRewriteRules.FileType(declaration.SyntaxTree) is { } fileType)
        {
            return $"'{method.Name}' is not rewritten, because its file declares the file type '{fileType.Identifier.ValueText}'";
        }

        return $"'{method.Name}' is not rewritten, because it is not eligible for a tier 3 copy";
    }

    /// <summary>Why the copy of a method keeps the tier 2 form of a call, when <see cref="CopyBuilder.Tier3Statement"/> returns null.</summary>
    private static string StatementReason(InvocationExpressionSyntax call, CallKind kind, SyntaxNode body)
    {
        if (VerifyCalls.RewritableStatement(call, body) is not { } statement)
        {
            return call.Ancestors().TakeWhile(node => node != body).Any(node => node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
                ? "The statement is not rewritten, because it is inside a lambda or a local function"
                : "The call is not rewritten, because its result is used";
        }

        if (VerifyCalls.Argument(call, VerifyCalls.ExpressionParameter, 2) is not null)
        {
            return "The call is not rewritten, because it passes its own expression argument";
        }

        if (kind == CallKind.VerifyWithMessage && VerifyCalls.Argument(call, VerifyCalls.MessageParameter, 1) is not InterpolatedStringExpressionSyntax)
        {
            return "The call is not rewritten, because its message is not an interpolated string";
        }

        if (kind is CallKind.VerifyLambda or CallKind.CheckLambda)
        {
            return VerifyCalls.LambdaBody(VerifyCalls.Argument(call, VerifyCalls.ConditionParameter)) is null
                ? "The call is not rewritten, because its argument is not a lambda with no parameters and an expression body"
                : "The call is not rewritten, because its lambda declares a variable or uses a query, which the copy cannot move into the method";
        }

        return statement is ArrowExpressionClauseSyntax
            ? "The call is not rewritten, because the method returns its result"
            : "The call is not rewritten";
    }

    /// <param name="Reason">A sentence without its period that says why the failure lists no values.</param>
    /// <param name="LambdaFix">Whether <c>Verify(() =&gt; condition)</c> would compile, lose nothing and list values.</param>
    internal sealed record Finding(string Reason, bool LambdaFix);
}
