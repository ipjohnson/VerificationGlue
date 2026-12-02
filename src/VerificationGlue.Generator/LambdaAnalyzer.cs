using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using VerificationGlue.Shared;

namespace VerificationGlue.Generator;

/// <summary>
/// Reports <c>Verify(condition)</c> and <c>Check(condition)</c> in a test method when
/// <c>Verify(() =&gt; condition)</c> would compile and lose nothing.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LambdaAnalyzer : DiagnosticAnalyzer
{
    public const string SeverityProperty = "build_property.VerificationGlueLambdaSeverity";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Diagnostics.PreferLambda);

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
            var tier = TierAnalyzer.Severity(options) is not null;
            start.RegisterOperationAction(operation => AnalyzeInvocation(operation, severity, rewrite, tier), OperationKind.Invocation);
        });
    }

    /// <summary>The severity that <c>VerificationGlueLambdaSeverity</c> sets, or null for <c>none</c>.</summary>
    public static DiagnosticSeverity? Severity(AnalyzerConfigOptions options)
    {
        options.TryGetValue(SeverityProperty, out var value);
        return value?.Trim().ToLowerInvariant() switch
        {
            "none" => null,
            "warning" => DiagnosticSeverity.Warning,
            "error" => DiagnosticSeverity.Error,
            _ => DiagnosticSeverity.Info,
        };
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, DiagnosticSeverity severity, bool rewrite, bool tier)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (LambdaCondition(invocation) is not { } condition ||
            invocation.Syntax.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { } declaration ||
            invocation.SemanticModel is not { } model ||
            model.GetDeclaredSymbol(declaration, context.CancellationToken) is not IMethodSymbol method ||
            !IsTestMethod(method) ||
            (rewrite && VerifyRewriteRules.WillRewrite(method)) ||
            Loss(condition, declaration, invocation.Syntax.Span.End, model, context.CancellationToken) is not null ||
            (tier && TierAnalyzer.Find(invocation, rewrite, context.CancellationToken) is not null))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Diagnostics.PreferLambda,
            condition.Syntax.GetLocation(),
            severity,
            additionalLocations: null,
            properties: null,
            invocation.TargetMethod.Name,
            condition.Syntax.ToString()));
    }

    /// <summary>
    /// True for a method with an attribute named <c>Fact</c>, <c>Theory</c> or <c>Verify</c>, or
    /// a name that starts with <c>Test</c> or ends with <c>Test</c> or <c>TestMethod</c>, in any namespace.
    /// </summary>
    public static bool IsTestMethod(IMethodSymbol method) =>
        method.GetAttributes().Any(attribute => IsTestAttribute(attribute.AttributeClass, out _));

    /// <summary>
    /// Whether the attribute's name, without the <c>Attribute</c> suffix, is <c>Fact</c>, <c>Theory</c>
    /// or <c>Verify</c>, or starts with <c>Test</c> or ends with <c>Test</c> or <c>TestMethod</c>.
    /// </summary>
    public static bool IsTestAttribute(INamedTypeSymbol? attribute, out string name)
    {
        name = attribute?.Name ?? "";
        if (name.EndsWith("Attribute", StringComparison.Ordinal))
        {
            name = name.Substring(0, name.Length - "Attribute".Length);
        }

        return name is "Fact" or "Theory" or "Verify" ||
               name.StartsWith("Test", StringComparison.Ordinal) ||
               name.EndsWith("Test", StringComparison.Ordinal) ||
               name.EndsWith("TestMethod", StringComparison.Ordinal);
    }

    /// <summary>
    /// The condition of a <c>Verify(bool)</c> or <c>Check(bool)</c> statement that has the shape of
    /// <c>Verify(() =&gt; condition)</c>: no message, no explicit expression, an unused result and a
    /// condition that is not a constant. Null for any other call.
    /// </summary>
    public static IOperation? LambdaCondition(IInvocationOperation invocation) =>
        VerifyCalls.KindOf(invocation.TargetMethod) is CallKind.Verify or CallKind.Check &&
        invocation.Parent is IExpressionStatementOperation &&
        !invocation.Arguments.Any(argument => argument.ArgumentKind == ArgumentKind.Explicit && argument.Parameter?.Name is VerifyCalls.ExpressionParameter or VerifyCalls.MessageParameter) &&
        invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == VerifyCalls.ConditionParameter)?.Value is { ConstantValue.HasValue: false } condition
            ? condition
            : null;

    /// <summary>
    /// Why <c>() =&gt; condition</c> would not compile, or would lose what <c>Verify(bool)</c> gives
    /// the code after the call: an <c>out var</c> the condition declares, a value assigned through
    /// <c>out</c>, or a null state that <c>[DoesNotReturnIf(false)]</c> narrows. A call of a
    /// <c>[VerifyHelper]</c> method counts too, because the lambda's check keeps its tier 2 form.
    /// Null when the lambda loses nothing. The reason completes a sentence that starts with "because".
    /// </summary>
    /// <remarks>
    /// A pattern variable is not definitely assigned after <c>Verify(bool)</c>, so later code cannot read it.
    /// A null state counts for any part that is maybe-null in the condition and named again later,
    /// which also covers <c>?.</c>, dereferences and calls such as <c>string.IsNullOrEmpty</c>.
    /// </remarks>
    public static string? Loss(IOperation condition, SyntaxNode method, int callEnd, SemanticModel model, CancellationToken token)
    {
        var usedLater = new Dictionary<ISymbol, bool>(SymbolEqualityComparer.Default);
        foreach (var operation in Evaluated(condition))
        {
            switch (operation)
            {
                case IAwaitOperation:
                    return "the condition awaits, which a lambda cannot do";
                case IInvocationOperation { TargetMethod: var called } when VerifyHelpers.IsHelper(called):
                    return $"the condition calls the [VerifyHelper] method '{called.Name}', which keeps its tier 2 form in a lambda";
                case IAssignmentOperation or IIncrementOrDecrementOperation:
                    return "the condition assigns a value";
                case IArgumentOperation { Parameter.RefKind: RefKind.Out, Value: not IDeclarationExpressionOperation }:
                    return "the condition assigns a variable through 'out'";
                case IInstanceReferenceOperation { Type.IsValueType: true }:
                    return "the condition reads 'this' in a struct, which a lambda cannot capture";
                case ILocalReferenceOperation { Local: var local } when local.RefKind != RefKind.None || local.IsFixed || local.Type.IsRefLikeType:
                    return $"the condition reads '{local.Name}', {(local.Type.IsRefLikeType ? "a ref struct" : "a ref or fixed local")}, which a lambda cannot capture";
                case IParameterReferenceOperation { Parameter: var parameter } when parameter.RefKind != RefKind.None || parameter.Type.IsRefLikeType:
                    return $"the condition reads '{parameter.Name}', {(parameter.Type.IsRefLikeType ? "a ref struct" : "a ref, in or out parameter")}, which a lambda cannot capture";
                case ILocalReferenceOperation { IsDeclaration: true, Local: var declared }:
                    usedLater[declared] = true;
                    break;
                case ILocalReferenceOperation or IParameterReferenceOperation or IFieldReferenceOperation or IPropertyReferenceOperation
                    when model.GetTypeInfo(operation.Syntax, token).Nullability.FlowState == NullableFlowState.MaybeNull:
                    var referenced = Referenced(operation)!;
                    if (!usedLater.ContainsKey(referenced))
                    {
                        usedLater[referenced] = false;
                    }

                    break;
            }
        }

        if (usedLater.Count == 0)
        {
            return null;
        }

        foreach (var name in method.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (name.SpanStart >= callEnd &&
                model.GetSymbolInfo(name, token).Symbol is { } symbol &&
                usedLater.TryGetValue(symbol, out var declared))
            {
                return declared
                    ? $"a later line reads '{symbol.Name}', which the condition declares"
                    : $"a later line relies on the condition to show that '{symbol.Name}' is not null";
            }
        }

        return null;
    }

    private static ISymbol? Referenced(IOperation operation) => operation switch
    {
        ILocalReferenceOperation local => local.Local,
        IParameterReferenceOperation parameter => parameter.Parameter,
        IFieldReferenceOperation field => field.Field,
        IPropertyReferenceOperation property => property.Property,
        _ => null,
    };

    /// <summary>The operation and its descendants, without the bodies of lambdas and local functions.</summary>
    private static IEnumerable<IOperation> Evaluated(IOperation root)
    {
        var pending = new Stack<IOperation>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var operation = pending.Pop();
            yield return operation;
            foreach (var child in operation.ChildOperations)
            {
                if (child is not (IAnonymousFunctionOperation or ILocalFunctionOperation))
                {
                    pending.Push(child);
                }
            }
        }
    }
}
