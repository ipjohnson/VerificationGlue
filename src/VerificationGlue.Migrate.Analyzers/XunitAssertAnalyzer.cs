using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Migrate.Analyzers;

/// <summary>
/// Reports an xunit <c>Assert</c> call that a check of <c>VerificationGlue.Fluent</c> or
/// <c>VerifySyntax</c> can replace, when the new check fails on every value on which the
/// <c>Assert</c> call fails. The properties of the diagnostic tell <c>XunitAssertCodeFix</c> what to
/// write, with the keys of <see cref="ShouldlyAnalyzer"/>.
/// </summary>
/// <remarks>
/// A call is left alone when its rewrite could pass where <c>Assert</c> fails: a comparer, a precision,
/// a string option, a type that xunit compares with <see cref="System.IComparable"/> or item by item,
/// an exception inspector and a parameter name.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class XunitAssertAnalyzer : DiagnosticAnalyzer
{
    /// <summary><c>true</c> when the subject is not a primary expression, so the rewrite writes it in parentheses before <c>.Should()</c>.</summary>
    public const string ParenthesizeKey = "Parenthesize";

    private const string UserMessage = "userMessage";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Diagnostics.XunitAssertCall);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName("VerificationGlue.Fluent.ShouldExtensions") is null ||
                start.Compilation.GetTypeByMetadataName("Xunit.Assert") is not { } assert)
            {
                return;
            }

            start.RegisterOperationAction(operation => Analyze(operation, assert), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol assert)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType, assert) ||
            invocation.Syntax is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax } syntax ||
            invocation.SemanticModel is not { } model ||
            Call.Read(invocation, syntax, model) is not { } call ||
            RewriteOf(call) is not { } rewrite ||
            !rewrite.IsComplete(call) ||
            !Binds(call, rewrite))
        {
            return;
        }

        var subject = call.Written[rewrite.Subject];
        var properties = ImmutableDictionary.CreateBuilder<string, string?>();
        properties[ShouldlyAnalyzer.FormKey] = rewrite.Form;
        properties[ShouldlyAnalyzer.CheckKey] = rewrite.Check;
        properties[ShouldlyAnalyzer.ArgumentsKey] = string.Join(",", rewrite.Arguments.Select(name => call.Written[name]));
        properties[ShouldlyAnalyzer.BecauseKey] = rewrite.Because is { } because ? call.Written[because].ToString(CultureInfo.InvariantCulture) : "";
        properties[ShouldlyAnalyzer.WhichKey] = "false";
        properties[ShouldlyAnalyzer.SubjectKey] = subject.ToString(CultureInfo.InvariantCulture);
        properties[ShouldlyAnalyzer.WrapKey] = "false";
        properties[ShouldlyAnalyzer.TypeArgumentsKey] = rewrite.TypeArguments ? "true" : "false";
        properties[ParenthesizeKey] = rewrite.Form == "Fluent" && NeedsParentheses(syntax.ArgumentList.Arguments[subject].Expression) ? "true" : "false";

        context.ReportDiagnostic(Diagnostic.Create(
            Diagnostics.XunitAssertCall,
            syntax.GetLocation(),
            properties.ToImmutable(),
            "Assert." + call.Method.Name,
            rewrite.Shown(call)));
    }

    private static Rewrite? RewriteOf(Call call)
    {
        var name = call.Method.Name;
        switch (name)
        {
            case "Equal":
                return Equal(call, "Be");
            case "NotEqual":
                return Equal(call, "NotBe");
            case "True":
            case "False":
                return call.Method.Parameters[0].Name == "condition" ? Rewrite.Fluent("Be" + name, "condition").WithBecause(call) : null;
            case "Null":
                return IsNullCheck(call) ? Rewrite.Fluent("BeNull", call.Method.Parameters[0].Name) : null;
            case "NotNull":
                // NotNull(object) returns nothing. The overload for a nullable struct returns its value, which NotNull(value) also returns.
                return !IsNullCheck(call) ? null
                    : !call.Method.ReturnsVoid && call.Used ? Rewrite.Syntax("NotNull", "value")
                    : Rewrite.Fluent("NotBeNull", call.Method.Parameters[0].Name);
            case "IsType":
                return IsTypeCheck(call) ? Rewrite.Syntax("IsExactly", "object").WithTypeArguments() : null;
            case "IsAssignableFrom":
                return IsTypeCheck(call) ? Rewrite.Syntax("Is", "object").WithTypeArguments() : null;
            case "Throws":
                return Throws(call, "ThrowsExactly");
            case "ThrowsAny":
                return Throws(call, "Throws");
            case "ThrowsAsync":
                return ThrowsAsync(call, "ThrowsExactlyAsync");
            case "ThrowsAnyAsync":
                return ThrowsAsync(call, "ThrowsAsync");
            default:
                return null;
        }
    }

    /// <summary>
    /// <c>Equal&lt;T&gt;(T, T)</c> and <c>NotEqual&lt;T&gt;(T, T)</c>, and the overloads of <c>Equal</c> for two
    /// strings, two <see cref="System.DateTime"/> values and two <see cref="System.DateTimeOffset"/> values.
    /// </summary>
    /// <remarks>
    /// xunit's <c>AssertEqualityComparer</c> picks its comparison by the run-time type of the values, so only a
    /// type on which it agrees with <see cref="System.Collections.Generic.EqualityComparer{T}.Default"/> is
    /// rewritten. The actual value must have the compared type, so <c>Should()</c> starts the checks of that type.
    /// The rewrite evaluates the actual value before the expected value, so one of them must be free of calls.
    /// </remarks>
    private static Rewrite? Equal(Call call, string check)
    {
        var method = call.Method;
        if (method.Parameters.Length != 2 || method.Parameters[0].Name != "expected" || method.Parameters[1].Name != "actual")
        {
            return null;
        }

        ITypeSymbol compared;
        if (method.IsGenericMethod)
        {
            if (!SymbolEqualityComparer.Default.Equals(method.OriginalDefinition.Parameters[0].Type, method.OriginalDefinition.TypeParameters[0]))
            {
                return null;
            }

            compared = method.TypeArguments[0];
        }
        else
        {
            compared = method.Parameters[0].Type;
            if (compared.SpecialType is not (SpecialType.System_String or SpecialType.System_DateTime) && !IsType(compared, "System.DateTimeOffset"))
            {
                return null;
            }
        }

        if (!ComparesLikeEquals(compared) ||
            !call.Values.TryGetValue("expected", out var expected) ||
            !call.Values.TryGetValue("actual", out var actual) ||
            !SymbolEqualityComparer.Default.Equals(NaturalType(actual), compared) ||
            (!IsFreeOfCalls(expected) && !IsFreeOfCalls(actual)))
        {
            return null;
        }

        return Rewrite.Fluent(check, "actual", "expected").Comparing(compared);
    }

    /// <summary>
    /// <see cref="Equality.ComparesTheSame"/>, without the types that xunit takes apart: a
    /// <c>KeyValuePair</c>, whose key and value it compares with its own comparer, an async sequence and an
    /// <see cref="System.Collections.IStructuralEquatable"/>.
    /// </summary>
    private static bool ComparesLikeEquals(ITypeSymbol type)
    {
        if (!Equality.ComparesTheSame(type))
        {
            return false;
        }

        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            type = nullable.TypeArguments[0];
        }

        return !IsType(type.OriginalDefinition, "System.Collections.Generic.KeyValuePair`2") &&
            !type.AllInterfaces.Any(contract =>
                IsType(contract.OriginalDefinition, "System.Collections.Generic.IAsyncEnumerable`1") ||
                IsType(contract, "System.Collections.IStructuralEquatable"));
    }

    /// <summary><c>Null</c> or <c>NotNull</c> on an object or a nullable struct. The overloads for a pointer are left alone.</summary>
    private static bool IsNullCheck(Call call) =>
        call.Method.Parameters.Length == 1 && call.Method.Parameters[0].Type is not IPointerTypeSymbol;

    /// <summary><c>IsType&lt;T&gt;(object)</c> and <c>IsAssignableFrom&lt;T&gt;(object)</c>. The overloads with a <see cref="System.Type"/> or <c>exactMatch</c> are left alone.</summary>
    private static bool IsTypeCheck(Call call) =>
        call.Method.IsGenericMethod && call.Method.Parameters.Length == 1;

    /// <summary>
    /// <c>Throws&lt;T&gt;</c> and <c>ThrowsAny&lt;T&gt;</c> on an <see cref="System.Action"/> or a
    /// <c>Func&lt;object&gt;</c>. The overloads with a parameter name or an inspector are left alone.
    /// </summary>
    private static Rewrite? Throws(Call call, string form)
    {
        var method = call.Method;
        if (!method.IsGenericMethod || method.Parameters.Length != 1 || method.Parameters[0].Name != "testCode")
        {
            return null;
        }

        var action = method.Parameters[0].Type;
        if (!(IsType(action, "System.Action") || (IsType(action.OriginalDefinition, "System.Func`1") && ((INamedTypeSymbol)action).TypeArguments[0].SpecialType == SpecialType.System_Object)) ||
            call.ArgumentSyntax("testCode") is AnonymousFunctionExpressionSyntax { AsyncKeyword.RawKind: not 0 })
        {
            return null;
        }

        return Rewrite.Syntax(form, "testCode").WithTypeArguments();
    }

    /// <summary><c>ThrowsAsync&lt;T&gt;</c> and <c>ThrowsAnyAsync&lt;T&gt;</c> on a <c>Func&lt;Task&gt;</c>. The overloads with a parameter name or an inspector are left alone.</summary>
    private static Rewrite? ThrowsAsync(Call call, string form)
    {
        var method = call.Method;
        return method.IsGenericMethod && method.Parameters.Length == 1 && method.Parameters[0].Name == "testCode" &&
            IsType(method.Parameters[0].Type.OriginalDefinition, "System.Func`1")
            ? Rewrite.Syntax(form, "testCode").WithTypeArguments()
            : null;
    }

    private static ITypeSymbol? NaturalType(IOperation value) =>
        value is IConversionOperation { IsImplicit: true } conversion ? conversion.Operand.Type : value.Type;

    /// <summary>
    /// Whether evaluating the value runs no code that could change state: no method, constructor, user-defined
    /// operator or conversion, assignment, increment or await. A property read counts as free of calls.
    /// </summary>
    private static bool IsFreeOfCalls(IOperation value) =>
        value.ConstantValue.HasValue ||
        !value.DescendantsAndSelf().Any(operation => operation is
            IInvocationOperation or
            IObjectCreationOperation or
            IAwaitOperation or
            IAssignmentOperation or
            IIncrementOrDecrementOperation or
            IAnonymousFunctionOperation or
            IDynamicInvocationOperation or
            IDynamicObjectCreationOperation or
            IDynamicMemberReferenceOperation or
            IDynamicIndexerAccessOperation or
            IBinaryOperation { OperatorMethod: not null } or
            IUnaryOperation { OperatorMethod: not null } or
            IConversionOperation { OperatorMethod: not null });

    /// <summary>Whether <c>.Should()</c> after the expression would bind to only a part of it, as in <c>a &gt; b</c> or <c>-1</c>.</summary>
    private static bool NeedsParentheses(ExpressionSyntax expression) =>
        expression is not (
            IdentifierNameSyntax or
            MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression } or
            InvocationExpressionSyntax or
            ElementAccessExpressionSyntax or
            LiteralExpressionSyntax or
            ParenthesizedExpressionSyntax or
            ThisExpressionSyntax or
            ObjectCreationExpressionSyntax or
            InterpolatedStringExpressionSyntax or
            TypeOfExpressionSyntax or
            DefaultExpressionSyntax or
            PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression });

    private static bool IsType(ITypeSymbol type, string metadataName)
    {
        var dot = metadataName.LastIndexOf('.');
        return type.MetadataName == metadataName.Substring(dot + 1) && type.ContainingNamespace?.ToDisplayString() == metadataName.Substring(0, dot);
    }

    /// <summary>Binds the rewrite in the static form of its calls, which needs no using directive.</summary>
    private static bool Binds(Call call, Rewrite rewrite)
    {
        var subject = call.ArgumentText(rewrite.Subject);
        if (rewrite.Form != "Fluent")
        {
            // The fix writes the name without its class, so no other method of that name may be in scope.
            if (call.Model.LookupSymbols(call.Syntax.SpanStart, name: rewrite.Form).Any(symbol => symbol.ContainingType?.ToDisplayString() != "VerificationGlue.VerifySyntax"))
            {
                return false;
            }

            var typeArguments = rewrite.TypeArguments ? call.TypeArgumentText : "";
            return BindsAs(call, rewrite.Form, "global::VerificationGlue.VerifySyntax." + rewrite.Form + typeArguments + "(" + subject + ")") is not null;
        }

        var arguments = rewrite.Arguments.Select(call.ArgumentText).ToList();
        if (rewrite.Because is { } because)
        {
            arguments.Add(call.ArgumentText(because));
        }

        var bound = BindsAs(call, rewrite.Check, "global::VerificationGlue.Fluent.ShouldExtensions.Should(" + subject + ")." + rewrite.Check + "(" + string.Join(", ", arguments) + ")");
        return bound is not null &&
            (rewrite.Compared is null || (bound.Parameters.Length > 0 && SymbolEqualityComparer.Default.Equals(bound.Parameters[0].Type, rewrite.Compared)));
    }

    private static IMethodSymbol? BindsAs(Call call, string name, string text)
    {
        var expression = SyntaxFactory.ParseExpression(text);
        var symbol = call.Model.GetSpeculativeSymbolInfo(call.Syntax.SpanStart, expression, SpeculativeBindingOption.BindAsExpression).Symbol;
        return symbol is IMethodSymbol bound && bound.Name == name ? bound : null;
    }

    /// <summary>An <c>Assert</c> call, with the parameters its source names or passes by position.</summary>
    private sealed class Call
    {
        private Call(InvocationExpressionSyntax syntax, SemanticModel model, IMethodSymbol method, Dictionary<string, int> written, Dictionary<string, IOperation> values)
        {
            Syntax = syntax;
            Model = model;
            Method = method;
            Written = written;
            Values = values;
        }

        public InvocationExpressionSyntax Syntax { get; }

        public SemanticModel Model { get; }

        public IMethodSymbol Method { get; }

        /// <summary>The index in the argument list of each parameter the source passes.</summary>
        public Dictionary<string, int> Written { get; }

        public Dictionary<string, IOperation> Values { get; }

        public string TypeArgumentText => Syntax.Expression is MemberAccessExpressionSyntax { Name: GenericNameSyntax generic } ? generic.TypeArgumentList.ToString() : "";

        /// <summary>Whether the call's value is read, so the rewrite must give the same value.</summary>
        public bool Used => Syntax.Parent is not ExpressionStatementSyntax;

        public static Call? Read(IInvocationOperation operation, InvocationExpressionSyntax syntax, SemanticModel model)
        {
            var written = new Dictionary<string, int>();
            var values = new Dictionary<string, IOperation>();
            foreach (var argument in operation.Arguments)
            {
                if (argument.ArgumentKind == ArgumentKind.DefaultValue || argument.Parameter is null)
                {
                    continue;
                }

                if (argument.ArgumentKind != ArgumentKind.Explicit || argument.Syntax is not ArgumentSyntax source)
                {
                    return null;
                }

                written[argument.Parameter.Name] = syntax.ArgumentList.Arguments.IndexOf(source);
                values[argument.Parameter.Name] = argument.Value;
            }

            return new Call(syntax, model, operation.TargetMethod, written, values);
        }

        public string ArgumentText(string name) => Syntax.ArgumentList.Arguments[Written[name]].Expression.ToString();

        public ExpressionSyntax? ArgumentSyntax(string name) =>
            Written.TryGetValue(name, out var index) ? Syntax.ArgumentList.Arguments[index].Expression : null;
    }

    /// <summary>What the code fix writes in place of a call.</summary>
    private sealed class Rewrite
    {
        private Rewrite(string form, string check, string subject, IReadOnlyList<string> arguments)
        {
            Form = form;
            Check = check;
            Subject = subject;
            Arguments = arguments;
        }

        /// <summary><c>Fluent</c>, or the name of the method of <c>VerifySyntax</c>.</summary>
        public string Form { get; }

        public string Check { get; }

        /// <summary>The name of the parameter whose argument is the subject.</summary>
        public string Subject { get; }

        public IReadOnlyList<string> Arguments { get; }

        public string? Because { get; private set; }

        public bool TypeArguments { get; private set; }

        /// <summary>The type that <c>Assert.Equal</c> compares, which the bound check must take.</summary>
        public ITypeSymbol? Compared { get; private set; }

        public static Rewrite Fluent(string check, string subject, params string[] arguments) => new("Fluent", check, subject, arguments);

        public static Rewrite Syntax(string form, string subject) => new(form, form, subject, []);

        /// <summary>Passes the user message as <c>because</c>. A null literal is dropped.</summary>
        public Rewrite WithBecause(Call call)
        {
            if (call.Values.TryGetValue(UserMessage, out var message) &&
                (message is IConversionOperation conversion ? conversion.Operand : message) is not ILiteralOperation { ConstantValue: { HasValue: true, Value: null } })
            {
                Because = UserMessage;
            }

            return this;
        }

        public Rewrite WithTypeArguments()
        {
            TypeArguments = true;
            return this;
        }

        public Rewrite Comparing(ITypeSymbol type)
        {
            Compared = type;
            return this;
        }

        public string Shown(Call call)
        {
            if (Form != "Fluent")
            {
                return Form + (TypeArguments ? call.TypeArgumentText : "") + "(...)";
            }

            return "Should()." + Check + "(" + (Arguments.Count + (Because is null ? 0 : 1) > 0 ? "..." : "") + ")";
        }

        /// <summary>Whether the rewrite carries or may drop each parameter the source passes, and has its subject.</summary>
        public bool IsComplete(Call call) =>
            call.Written.ContainsKey(Subject) &&
            Arguments.All(call.Written.ContainsKey) &&
            call.Written.Keys.All(name => name == Subject || Arguments.Contains(name) || name == UserMessage);
    }
}
