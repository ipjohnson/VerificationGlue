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
/// Reports an xunit <c>Assert</c> call that a check of <c>VerificationGlue.Fluent</c>,
/// <c>VerifySyntax</c> or <c>VerificationGlue.Tests.Skip</c> can replace, when the new check fails on
/// every value on which the <c>Assert</c> call fails. The properties of the diagnostic tell
/// <c>XunitAssertCodeFix</c> what to write, with the keys of <see cref="ShouldlyAnalyzer"/>.
/// </summary>
/// <remarks>
/// A call is left alone when its rewrite could pass where <c>Assert</c> fails: a comparer, a precision,
/// a string option, a string comparison under the current culture, a type that xunit compares with
/// <see cref="System.IComparable"/> or item by item, a collection typed as an interface, a predicate,
/// an exception inspector and a parameter name.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class XunitAssertAnalyzer : DiagnosticAnalyzer
{
    /// <summary><c>true</c> when the subject is not a primary expression, so the rewrite writes it in parentheses before <c>.Should()</c>.</summary>
    public const string ParenthesizeKey = "Parenthesize";

    /// <summary><c>true</c> when <c>Skip</c> is not in scope at the call, so the fix adds <c>using VerificationGlue.Tests;</c>.</summary>
    public const string ImportKey = "Import";

    /// <summary>The form of a rewrite to a method of <c>VerificationGlue.Tests.Skip</c>.</summary>
    public const string SkipForm = "Skip";

    private const string UserMessage = "userMessage";

    private const string SkipNamespace = "VerificationGlue.Tests";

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
            !KeepsOrder(call, rewrite) ||
            !Binds(call, rewrite, out var import))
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
        properties[ImportKey] = import ? "true" : "false";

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
            case "Contains":
                return Contains(call, "Contain");
            case "DoesNotContain":
                return Contains(call, "NotContain");
            case "StartsWith":
                return OrdinalString(call, "StartWith");
            case "EndsWith":
                return OrdinalString(call, "EndWith");
            case "Empty":
                return IsEmptinessCheck(call) ? Rewrite.Fluent("BeEmpty", call.Method.Parameters[0].Name) : null;
            case "NotEmpty":
                return IsEmptinessCheck(call) ? Rewrite.Fluent("NotBeEmpty", call.Method.Parameters[0].Name) : null;
            case "Single":
                return Single(call);
            case "InRange":
                return InRange(call);
            case "Skip":
                return Rewrite.Skip("Test", "reason");
            case "SkipWhen":
                return IsNeverNull(call, "reason") ? Rewrite.Skip("When", "condition", "reason") : null;
            case "SkipUnless":
                return IsNeverNull(call, "reason") ? Rewrite.Skip("Unless", "condition", "reason") : null;
            default:
                return null;
        }
    }

    /// <summary>
    /// Whether the value is a constant other than null or an interpolated string. xunit fails a skip check with a
    /// null reason even when it does not skip. <c>Skip.When</c> and <c>Skip.Unless</c> read the reason only to skip.
    /// </summary>
    private static bool IsNeverNull(Call call, string name) =>
        call.Values.TryGetValue(name, out var value) &&
        (value.ConstantValue is { HasValue: true, Value: not null } || value is IInterpolatedStringOperation);

    /// <summary>
    /// <c>Contains</c> and <c>DoesNotContain</c> on a string with <see cref="System.StringComparison.Ordinal"/>, on an
    /// array or a <c>List&lt;T&gt;</c>, and <c>Contains</c> on a dictionary whose value is not read.
    /// </summary>
    /// <remarks>
    /// The overloads on a string without a comparison type compare under the current culture, which can find text
    /// that an ordinal search does not, and miss text that it finds. xunit looks for an item with its own
    /// comparer, so the item type must compare like <c>Equals</c>. A collection typed as an interface is left
    /// alone, because a set's own <c>Contains</c>, which xunit calls, can use another comparer.
    /// </remarks>
    private static Rewrite? Contains(Call call, string check)
    {
        var method = call.Method;
        if (method.Parameters.Length == 3 && method.Parameters[1].Name == "actualString")
        {
            return OrdinalString(call, check);
        }

        if (!method.IsGenericMethod || method.Parameters.Length != 2 || method.Parameters[0].Name != "expected" || method.Parameters[1].Name != "collection" ||
            !call.Values.TryGetValue("collection", out var collection))
        {
            return null;
        }

        var parameter = method.Parameters[1].Type.OriginalDefinition;
        if (IsType(parameter, "System.Collections.Generic.IEnumerable`1"))
        {
            var item = method.TypeArguments[0];
            return SymbolEqualityComparer.Default.Equals(ItemOf(NaturalType(collection)), item) && ComparesLikeEquals(item)
                ? Rewrite.Fluent(check, "collection", "expected").Comparing(item)
                : null;
        }

        return check == "Contain" && !call.Used && method.TypeArguments.Length == 2 && FindsKeysAsXunitDoes(parameter, method.TypeArguments[0])
            ? Rewrite.Fluent("ContainKey", "collection", "expected").Comparing(method.TypeArguments[0])
            : null;
    }

    /// <summary>
    /// Whether <c>ContainKey</c> fails wherever xunit's <c>Contains</c> on the dictionary type fails. Both look the
    /// key up with the dictionary's own <c>TryGetValue</c>. xunit fails on a null key. These dictionaries throw on
    /// one, and any other <see cref="System.Collections.Generic.IDictionary{TKey, TValue}"/> could accept it, so its
    /// key type must not hold null.
    /// </summary>
    private static bool FindsKeysAsXunitDoes(ITypeSymbol dictionary, ITypeSymbol key) =>
        IsType(dictionary, "System.Collections.Generic.Dictionary`2") ||
        IsType(dictionary, "System.Collections.Concurrent.ConcurrentDictionary`2") ||
        IsType(dictionary, "System.Collections.Immutable.ImmutableDictionary`2") ||
        (IsType(dictionary, "System.Collections.Generic.IDictionary`2") && key.IsValueType && key.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T);

    /// <summary>
    /// <c>Contains</c>, <c>DoesNotContain</c>, <c>StartsWith</c> and <c>EndsWith</c> on two strings with a comparison
    /// type of <see cref="System.StringComparison.Ordinal"/>, which the fluent checks use.
    /// </summary>
    private static Rewrite? OrdinalString(Call call, string check)
    {
        var parameters = call.Method.Parameters;
        return parameters.Length == 3 &&
            parameters[0].Type.SpecialType == SpecialType.System_String &&
            parameters[1].Type.SpecialType == SpecialType.System_String &&
            parameters[1].Name == "actualString" &&
            parameters[2].Name == "comparisonType" &&
            call.Values.TryGetValue("comparisonType", out var comparison) &&
            comparison.ConstantValue is { HasValue: true, Value: int value } &&
            value == (int)System.StringComparison.Ordinal
            ? Rewrite.Fluent(check, "actualString", parameters[0].Name).Allowing("comparisonType")
            : null;
    }

    /// <summary><c>Empty(IEnumerable)</c>, <c>Empty(string)</c> and <c>NotEmpty(IEnumerable)</c>. The overloads for an async sequence are left alone.</summary>
    private static bool IsEmptinessCheck(Call call) =>
        !call.Method.IsGenericMethod &&
        call.Method.Parameters.Length == 1 &&
        (call.Method.Parameters[0].Type.SpecialType == SpecialType.System_String || IsType(call.Method.Parameters[0].Type, "System.Collections.IEnumerable"));

    /// <summary>
    /// <c>Single&lt;T&gt;(IEnumerable&lt;T&gt;)</c> and <c>Single&lt;T&gt;(IEnumerable&lt;T&gt;, Predicate&lt;T&gt;)</c>,
    /// which return the item as <c>Single</c> of <c>VerifySyntax</c> does. The overloads on an untyped sequence,
    /// with an expected value, or on an async sequence are left alone.
    /// </summary>
    private static Rewrite? Single(Call call)
    {
        var parameters = call.Method.Parameters;
        if (!call.Method.IsGenericMethod || parameters.Length is 0 or > 2 || !IsType(parameters[0].Type.OriginalDefinition, "System.Collections.Generic.IEnumerable`1"))
        {
            return null;
        }

        return parameters.Length == 1
            ? Rewrite.Syntax("Single", "collection").WithTypeArguments()
            : parameters[1].Name == "predicate" ? Rewrite.Syntax("Single", "collection", "predicate").WithTypeArguments() : null;
    }

    /// <summary>
    /// <c>InRange&lt;T&gt;(actual, low, high)</c> on a number or a date, whose <c>CompareTo</c>, which xunit calls,
    /// agrees with the comparison <c>BeInRange</c> makes. The overload with a comparer is left alone.
    /// </summary>
    /// <remarks>
    /// <c>CompareTo</c> orders <c>NaN</c> before every number, so xunit passes a value above a <c>NaN</c> bound.
    /// <c>BeInRange</c> fails then, which is stricter.
    /// </remarks>
    private static Rewrite? InRange(Call call)
    {
        var method = call.Method;
        if (!method.IsGenericMethod || method.Parameters.Length != 3 || !call.Values.TryGetValue("actual", out var actual))
        {
            return null;
        }

        var compared = method.TypeArguments[0];
        var ordered = compared.SpecialType is
            SpecialType.System_Char or SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or
            SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or
            SpecialType.System_UInt64 or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal or
            SpecialType.System_DateTime ||
            IsType(compared, "System.DateTimeOffset") || IsType(compared, "System.TimeSpan") ||
            IsType(compared, "System.DateOnly") || IsType(compared, "System.TimeOnly");
        return ordered && SymbolEqualityComparer.Default.Equals(NaturalType(actual), compared)
            ? Rewrite.Fluent("BeInRange", "actual", "low", "high")
            : null;
    }

    /// <summary>
    /// <c>Equal(double, double, double tolerance)</c>, when the expected value is a finite constant.
    /// </summary>
    /// <remarks>
    /// xunit passes two <c>NaN</c> values, and <c>BeApproximately</c> throws on an expected <c>NaN</c>. The overload
    /// for <see cref="float"/> is left alone, as VGX0001 leaves Shouldly's, because its difference is a float.
    /// </remarks>
    private static Rewrite? Tolerance(Call call)
    {
        var parameters = call.Method.Parameters;
        return parameters[0].Type.SpecialType == SpecialType.System_Double &&
            call.Values.TryGetValue("expected", out var expected) &&
            expected.ConstantValue is { HasValue: true, Value: double value } &&
            !double.IsNaN(value) && !double.IsInfinity(value) &&
            call.Values.TryGetValue("actual", out var actual) &&
            NaturalType(actual)?.SpecialType == SpecialType.System_Double
            ? Rewrite.Fluent("BeApproximately", "actual", "expected", "tolerance")
            : null;
    }

    /// <summary>
    /// <c>Equal</c> on two arrays or <c>List&lt;T&gt;</c> values of an item type that compares like <c>Equals</c>.
    /// xunit compares them item by item, as <c>Should().Equal</c> does. Each overload that such a call binds,
    /// <c>Equal&lt;T&gt;(T, T)</c>, <c>Equal&lt;T&gt;(T[], T[])</c> and
    /// <c>Equal&lt;T&gt;(IEnumerable&lt;T&gt;, IEnumerable&lt;T&gt;)</c>, compares that way.
    /// </summary>
    /// <remarks>xunit passes two nulls, and <c>Equal(null)</c> throws, so a null expected value is left alone.</remarks>
    private static Rewrite? Sequence(Call call)
    {
        if (!call.Method.IsGenericMethod ||
            !call.Values.TryGetValue("expected", out var expected) ||
            !call.Values.TryGetValue("actual", out var actual) ||
            (expected is IConversionOperation conversion ? conversion.Operand : expected).ConstantValue is { HasValue: true, Value: null })
        {
            return null;
        }

        var item = ItemOf(NaturalType(actual));
        return item is not null && SymbolEqualityComparer.Default.Equals(ItemOf(NaturalType(expected)), item) && ComparesLikeEquals(item)
            ? Rewrite.Fluent("Equal", "actual", "expected")
            : null;
    }

    /// <summary>The item type of a one-dimensional array or a <c>List&lt;T&gt;</c>, or null for any other type.</summary>
    private static ITypeSymbol? ItemOf(ITypeSymbol? type) => type switch
    {
        IArrayTypeSymbol { Rank: 1 } array => array.ElementType,
        INamedTypeSymbol named when IsType(named.OriginalDefinition, "System.Collections.Generic.List`1") => named.TypeArguments[0],
        _ => null,
    };

    /// <summary>
    /// <c>Equal&lt;T&gt;(T, T)</c> and <c>NotEqual&lt;T&gt;(T, T)</c>, and the overloads of <c>Equal</c> for two
    /// strings, two <see cref="System.DateTime"/> values and two <see cref="System.DateTimeOffset"/> values.
    /// </summary>
    /// <remarks>
    /// xunit's <c>AssertEqualityComparer</c> picks its comparison by the run-time type of the values, so only a
    /// type on which it agrees with <see cref="System.Collections.Generic.EqualityComparer{T}.Default"/> is
    /// rewritten. The actual value must have the compared type, so <c>Should()</c> starts the checks of that type.
    /// </remarks>
    private static Rewrite? Equal(Call call, string check)
    {
        var method = call.Method;
        if (check == "Be" && method.Parameters.Length == 3 && method.Parameters[2].Name == "tolerance")
        {
            return Tolerance(call);
        }

        if (method.Parameters.Length != 2 || method.Parameters[0].Name != "expected" || method.Parameters[1].Name != "actual")
        {
            return null;
        }

        if (check == "Be" && Sequence(call) is { } sequence)
        {
            return sequence;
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
            !call.Values.ContainsKey("expected") ||
            !call.Values.TryGetValue("actual", out var actual) ||
            !SymbolEqualityComparer.Default.Equals(NaturalType(actual), compared))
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

    /// <summary>
    /// Whether the rewrite evaluates the values that are not free of calls in the order of the source. The fix
    /// writes the subject first, so <c>Assert.Equal(Next(), Next())</c> is left alone.
    /// </summary>
    private static bool KeepsOrder(Call call, Rewrite rewrite)
    {
        var source = call.Written.OrderBy(pair => pair.Value).Select(pair => pair.Key);
        var rewritten = new[] { rewrite.Subject }.Concat(rewrite.Arguments).Concat(rewrite.Because is { } because ? new[] { because } : new string[0]);
        return source.Where(name => !IsFreeOfCalls(call.Values[name]))
            .SequenceEqual(rewritten.Where(name => !IsFreeOfCalls(call.Values[name])));
    }

    /// <summary>Binds the rewrite in the static form of its calls, which needs no using directive.</summary>
    /// <param name="call">The <c>Assert</c> call.</param>
    /// <param name="rewrite">What the fix writes.</param>
    /// <param name="import">Whether the fix must add <c>using VerificationGlue.Tests;</c> for a rewrite to <c>Skip</c>.</param>
    private static bool Binds(Call call, Rewrite rewrite, out bool import)
    {
        import = false;
        var subject = call.ArgumentText(rewrite.Subject);
        var arguments = rewrite.Arguments.Select(call.ArgumentText).ToList();
        if (rewrite.Because is { } because)
        {
            arguments.Add(call.ArgumentText(because));
        }

        var all = string.Join(", ", new[] { subject }.Concat(arguments));
        if (rewrite.Form == SkipForm)
        {
            return BindsSkip(call, rewrite, all, out import);
        }

        if (rewrite.Form != "Fluent")
        {
            // The fix writes the name without its class, so no other method of that name may be in scope.
            if (call.Model.LookupSymbols(call.Syntax.SpanStart, name: rewrite.Form).Any(symbol => symbol.ContainingType?.ToDisplayString() != "VerificationGlue.VerifySyntax" && !IsImportedType(call, symbol)))
            {
                return false;
            }

            var typeArguments = rewrite.TypeArguments ? call.TypeArgumentText : "";
            return BindsAs(call, rewrite.Form, "global::VerificationGlue.VerifySyntax." + rewrite.Form + typeArguments + "(" + all + ")") is not null;
        }

        var should = "global::VerificationGlue.Fluent.ShouldExtensions.Should(" + subject + ")";
        var extension = string.Join(", ", new[] { should }.Concat(arguments)) + ")";
        if (rewrite.Check == "BeApproximately")
        {
            return BindsAs(call, rewrite.Check, "global::VerificationGlue.Fluent.ApproximateShouldExtensions.BeApproximately(" + extension) is not null;
        }

        var bound = BindsAs(call, rewrite.Check, should + "." + rewrite.Check + "(" + string.Join(", ", arguments) + ")");
        if (bound is null && rewrite.Check == "BeInRange")
        {
            // A number has BeInRange as a member. A date has it as an extension method.
            return BindsAs(call, rewrite.Check, "global::VerificationGlue.Fluent.ComparableShouldExtensions.BeInRange(" + extension) is not null;
        }

        return bound is not null &&
            (rewrite.Compared is null || (bound.Parameters.Length > 0 && SymbolEqualityComparer.Default.Equals(bound.Parameters[0].Type, rewrite.Compared)));
    }

    /// <summary>
    /// A type of an imported namespace, such as <see cref="float"/> as <c>System.Single</c>. An invocation of the
    /// name binds the method that <c>using static</c> gives, not the type. A type of a namespace that holds the
    /// call is found before the using directives, so it counts as a conflict.
    /// </summary>
    private static bool IsImportedType(Call call, ISymbol symbol)
    {
        if (symbol is not INamedTypeSymbol { ContainingType: null } type)
        {
            return false;
        }

        for (var space = call.Model.GetEnclosingSymbol(call.Syntax.SpanStart)?.ContainingNamespace; space is not null; space = space.ContainingNamespace)
        {
            if (SymbolEqualityComparer.Default.Equals(space, type.ContainingNamespace))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Binds <c>Skip.Test</c>, <c>Skip.When</c> or <c>Skip.Unless</c> of <c>VerificationGlue.Tests</c>. The name
    /// <c>Skip</c> must be that class or nothing at the call. When it is nothing, the fix adds
    /// <c>using VerificationGlue.Tests;</c>, so no type name in the file may bind to a type of another namespace
    /// that the directive would make ambiguous, such as <c>TestContext</c> or <c>[Trait]</c> of xunit.
    /// </summary>
    private static bool BindsSkip(Call call, Rewrite rewrite, string arguments, out bool import)
    {
        import = false;
        var bound = BindsAs(call, rewrite.Check, "global::" + SkipNamespace + ".Skip." + rewrite.Check + "(" + arguments + ")");
        if (bound is null)
        {
            return false;
        }

        var skip = bound.ContainingType;
        var found = call.Model.LookupSymbols(call.Syntax.SpanStart, name: "Skip");
        if (found.Any(symbol => !SymbolEqualityComparer.Default.Equals(symbol, skip)))
        {
            return false;
        }

        if (found.Length > 0)
        {
            return true;
        }

        import = true;
        return !Conflicts(call, skip.ContainingNamespace);
    }

    private static bool Conflicts(Call call, INamespaceSymbol space)
    {
        var names = new HashSet<string>(space.GetTypeMembers().Where(type => type.DeclaredAccessibility == Accessibility.Public).Select(type => type.Name));
        foreach (var name in call.Syntax.SyntaxTree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
        {
            if ((name.Parent is QualifiedNameSyntax qualified && qualified.Right == name) ||
                (name.Parent is MemberAccessExpressionSyntax access && access.Name == name) ||
                name.Parent is AliasQualifiedNameSyntax)
            {
                continue;
            }

            var text = name.Identifier.ValueText;
            if (!names.Contains(text) && !(name.Parent is AttributeSyntax && names.Contains(text + "Attribute")))
            {
                continue;
            }

            var symbol = call.Model.GetSymbolInfo(name).Symbol;
            var type = symbol as INamedTypeSymbol ?? (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor ? constructor.ContainingType : null);
            if (type is not null && !SymbolEqualityComparer.Default.Equals(type.ContainingNamespace, space))
            {
                return true;
            }
        }

        return false;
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

        /// <summary><c>Fluent</c>, <c>Skip</c>, or the name of the method of <c>VerifySyntax</c>.</summary>
        public string Form { get; }

        public string Check { get; }

        /// <summary>The name of the parameter whose argument is the subject.</summary>
        public string Subject { get; }

        public IReadOnlyList<string> Arguments { get; }

        public string? Because { get; private set; }

        public bool TypeArguments { get; private set; }

        /// <summary>The type that <c>Assert.Equal</c> compares, which the bound check must take.</summary>
        public ITypeSymbol? Compared { get; private set; }

        private HashSet<string> Allowed { get; } = [];

        public static Rewrite Fluent(string check, string subject, params string[] arguments) => new("Fluent", check, subject, arguments);

        public static Rewrite Syntax(string form, string subject, params string[] arguments) => new(form, form, subject, arguments);

        public static Rewrite Skip(string check, string subject, params string[] arguments) => new(SkipForm, check, subject, arguments);

        /// <summary>Lets the rewrite drop a parameter whose value the check already uses, such as an ordinal comparison type.</summary>
        public Rewrite Allowing(string name)
        {
            Allowed.Add(name);
            return this;
        }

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
            if (Form == SkipForm)
            {
                return "Skip." + Check + "(...)";
            }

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
            call.Written.Keys.All(name => name == Subject || Arguments.Contains(name) || name == UserMessage || Allowed.Contains(name));
    }
}
