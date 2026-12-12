using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Migrate.Analyzers;

/// <summary>
/// Reports a Shouldly call that a check of <c>VerificationGlue.Fluent</c>, <c>Throws</c> or
/// <c>ThrowsAsync</c> can replace, when the new check fails on every value on which the Shouldly call
/// fails. The properties of the diagnostic tell <c>ShouldlyCodeFix</c> what to write.
/// </summary>
/// <remarks>
/// A call is left alone when its rewrite could pass where Shouldly fails: a comparison that ignores
/// case or order, a comparer, a tolerance on a <see cref="float"/>, a type that Shouldly compares
/// with <see cref="System.IComparable"/> or item by item, and a collection whose own
/// <c>Contains</c> Shouldly calls.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ShouldlyAnalyzer : DiagnosticAnalyzer
{
    /// <summary><c>Fluent</c>, <c>Throws</c> or <c>ThrowsAsync</c>.</summary>
    public const string FormKey = "Form";

    /// <summary>The name of the fluent check, such as <c>Be</c>.</summary>
    public const string CheckKey = "Check";

    /// <summary>The indexes in the argument list of the arguments the check takes, in its order, separated by commas.</summary>
    public const string ArgumentsKey = "Arguments";

    /// <summary>The index of the custom message, which becomes <c>because</c>, or empty.</summary>
    public const string BecauseKey = "Because";

    /// <summary><c>true</c> when the call's value is used, so the rewrite ends with <c>.Which</c>.</summary>
    public const string WhichKey = "Which";

    /// <summary><c>Receiver</c>, or the index of the argument that is the subject.</summary>
    public const string SubjectKey = "Subject";

    /// <summary><c>true</c> when the subject is a task, which the rewrite wraps in <c>() =&gt;</c>.</summary>
    public const string WrapKey = "Wrap";

    /// <summary><c>true</c> when the rewrite keeps the type arguments of the Shouldly call.</summary>
    public const string TypeArgumentsKey = "TypeArguments";

    public const string Receiver = "Receiver";

    private const string CustomMessage = "customMessage";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Diagnostics.ShouldlyCall);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName("VerificationGlue.Fluent.ShouldExtensions") is null ||
                start.Compilation.GetTypeByMetadataName("Shouldly.Should") is null)
            {
                return;
            }

            start.RegisterOperationAction(Analyze, OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (invocation.TargetMethod.ContainingAssembly?.Name != "Shouldly" ||
            invocation.Syntax is not InvocationExpressionSyntax syntax ||
            invocation.SemanticModel is not { } model ||
            Call.Read(invocation, syntax, model) is not { } call ||
            RewriteOf(call) is not { } rewrite ||
            !rewrite.IsComplete() ||
            !Binds(call, rewrite))
        {
            return;
        }

        var properties = ImmutableDictionary.CreateBuilder<string, string?>();
        properties[FormKey] = rewrite.Form;
        properties[CheckKey] = rewrite.Check;
        properties[ArgumentsKey] = string.Join(",", rewrite.Arguments.Select(name => call.Written[name]));
        properties[BecauseKey] = rewrite.Because is { } because ? call.Written[because].ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        properties[WhichKey] = rewrite.Which ? "true" : "false";
        properties[SubjectKey] = rewrite.Subject is { } subject ? call.Written[subject].ToString(System.Globalization.CultureInfo.InvariantCulture) : Receiver;
        properties[WrapKey] = rewrite.Wrap ? "true" : "false";
        properties[TypeArgumentsKey] = rewrite.TypeArguments ? "true" : "false";

        context.ReportDiagnostic(Diagnostic.Create(
            Diagnostics.ShouldlyCall,
            syntax.GetLocation(),
            properties.ToImmutable(),
            call.Method.Name,
            rewrite.Shown()));
    }

    private static Rewrite? RewriteOf(Call call)
    {
        var name = call.Method.Name;
        switch (name)
        {
            case "ShouldBe":
                return ShouldBe(call);
            case "ShouldNotBe":
                return call.Has("comparer", "tolerance") || call.Element(call.TypeArgument) is not null || !ComparesTheSame(call.TypeArgument)
                    ? null
                    : call.Fluent("NotBe", "expected");
            case "ShouldBeNull":
                return call.Fluent("BeNull");
            case "ShouldNotBeNull":
                return call.Used ? null : call.Fluent("NotBeNull");
            case "ShouldBeTrue":
            case "ShouldBeFalse":
            case "ShouldBePositive":
            case "ShouldBeNegative":
            case "ShouldBeNullOrEmpty":
            case "ShouldNotBeNullOrEmpty":
            case "ShouldBeNullOrWhiteSpace":
            case "ShouldNotBeNullOrWhiteSpace":
            case "ShouldBeEmpty":
            case "ShouldNotBeEmpty":
                return call.Fluent(name.Substring("Should".Length));
            case "ShouldBeGreaterThan":
            case "ShouldBeGreaterThanOrEqualTo":
            case "ShouldBeLessThan":
            case "ShouldBeLessThanOrEqualTo":
                return call.Has("comparer") ? null : call.Fluent(name.Substring("Should".Length), "expected");
            case "ShouldBeInRange":
                return call.Fluent("BeInRange", "from", "to");
            case "ShouldBeSameAs":
            case "ShouldNotBeSameAs":
                return call.Fluent(name.Substring("Should".Length), "expected");
            case "ShouldBeOfType":
            case "ShouldBeAssignableTo":
                return call.Method.IsGenericMethod ? call.Fluent(name.Substring("Should".Length))?.WithTypeArguments().WithWhich(call.Used) : null;
            case "ShouldHaveSingleItem":
                return call.Fluent("ContainSingle")?.WithWhich(call.Used);
            case "ShouldContainKey":
            case "ShouldNotContainKey":
                return call.Fluent(name.Substring("Should".Length), "key");
            case "ShouldStartWith":
            case "ShouldEndWith":
                // Shouldly ignores case unless told not to. The ordinal check fails wherever that one fails.
                return call.Fluent(name.Substring("Should".Length), "expected")?.Allowing("caseSensitivity");
            case "ShouldContain":
                return call.Method.Parameters[0].Type.SpecialType == SpecialType.System_String
                    ? call.Fluent("Contain", "expected")?.Allowing("caseSensitivity")
                    : ItemCheck(call, "Contain");
            case "ShouldNotContain":
                // Shouldly fails on a null string, and NotContain passes on one, so the rewrite checks for null first.
                return call.Method.Parameters[0].Type.SpecialType == SpecialType.System_String
                    ? (call.IsConstant("caseSensitivity", 0) ? call.Fluent("NotBeNull().And.NotContain", "expected")?.Allowing("caseSensitivity") : null)
                    : ItemCheck(call, "NotContain");
            case "Throw":
            case "ShouldThrow":
                return Throw(call);
            case "ThrowAsync":
            case "ShouldThrowAsync":
                return ThrowAsync(call);
            default:
                return null;
        }
    }

    private static Rewrite? ShouldBe(Call call)
    {
        if (call.Has("options", "comparer", "caseSensitivity"))
        {
            return null;
        }

        var first = call.Method.Parameters[0].Type;
        if (call.Has("tolerance"))
        {
            // BeApproximately passes two equal infinities, which differ by NaN under Shouldly, so only a finite
            // expected double is rewritten. A float's difference is rounded to a float, which Shouldly does not do.
            return first.SpecialType == SpecialType.System_Decimal ||
                   (first.SpecialType == SpecialType.System_Double && call.Constant("expected") is double expected && !double.IsInfinity(expected) && !double.IsNaN(expected))
                ? call.Fluent("BeApproximately", "expected", "tolerance")
                : null;
        }

        if (call.Method.Parameters.Any(parameter => parameter.Name == "ignoreOrder"))
        {
            return call.Has("ignoreOrder") && !call.IsConstant("ignoreOrder", false)
                ? null
                : Sequence(call, call.Element(first));
        }

        if (first.SpecialType == SpecialType.System_String)
        {
            return call.Fluent("Be", "expected");
        }

        var compared = call.TypeArgument;
        return call.Element(compared) is { } element
            ? Sequence(call, element)
            : ComparesTheSame(compared) ? call.Fluent("Be", "expected") : null;
    }

    /// <summary><c>Equal</c>, which compares the items in order. A dictionary's <c>Equal</c> ignores the order, so it is left alone.</summary>
    /// <remarks>Shouldly passes two null sequences, and <c>Equal(null)</c> throws, so a null expected value is left alone.</remarks>
    private static Rewrite? Sequence(Call call, ITypeSymbol? element) =>
        element is null || !ComparesTheSame(element) || IsDictionary(call.SubjectType) ||
        (call.Values.TryGetValue("expected", out var expected) && Rewrite.IsNullLiteral(expected))
            ? null
            : call.Fluent("Equal", "expected")?.Allowing("ignoreOrder");

    /// <summary>
    /// Shouldly's <c>Contains</c> calls the collection's own <c>Contains</c>, which can use another comparer.
    /// An array and a <c>List</c> use the default comparer, as the fluent check does.
    /// </summary>
    private static Rewrite? ItemCheck(Call call, string check) =>
        call.Has("comparer", "tolerance", "elementPredicate", "expectedCount") || !IsArrayOrList(call.SubjectType)
            ? null
            : call.Fluent(check, "expected");

    private static Rewrite? Throw(Call call)
    {
        if (!call.Method.IsGenericMethod || call.Has(CustomMessage, "timeoutAfter"))
        {
            return null;
        }

        // Throws takes an Action. Shouldly waits for a task, and an async lambda would become async void.
        var action = call.Method.Parameters[0].Type;
        if (!(IsType(action, "System.Action") || (IsType(action.OriginalDefinition, "System.Func`1") && ((INamedTypeSymbol)action).TypeArguments[0].SpecialType == SpecialType.System_Object)) ||
            call.SubjectSyntax is AnonymousFunctionExpressionSyntax { AsyncKeyword.RawKind: not 0 })
        {
            return null;
        }

        return call.Throws("Throws");
    }

    private static Rewrite? ThrowAsync(Call call)
    {
        if (!call.Method.IsGenericMethod || call.Has(CustomMessage))
        {
            return null;
        }

        var subject = call.Method.Parameters[0].Type;
        if (IsType(subject.OriginalDefinition, "System.Func`1"))
        {
            return call.Throws("ThrowsAsync");
        }

        // Shouldly gets a task that has started, so a synchronous throw from the call that made it is not
        // Shouldly's to catch. Inside () => that throw would count, so only a local or a parameter is wrapped.
        return IsType(subject, "System.Threading.Tasks.Task") && call.SubjectOperation is ILocalReferenceOperation or IParameterReferenceOperation
            ? call.Throws("ThrowsAsync")?.WithWrap()
            : null;
    }

    /// <summary>
    /// Whether Shouldly and <see cref="System.Collections.Generic.EqualityComparer{T}.Default"/> agree on
    /// every pair of values of the type. Shouldly compares numbers by value, compares sequences item by
    /// item, and tries <see cref="System.IComparable"/> before <c>Equals</c>, so a type that is a sequence
    /// or comparable is left alone, apart from the types whose comparison agrees with their equality.
    /// </summary>
    internal static bool ComparesTheSame(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            type = nullable.TypeArguments[0];
        }

        switch (type.SpecialType)
        {
            case SpecialType.System_Boolean:
            case SpecialType.System_Char:
            case SpecialType.System_SByte:
            case SpecialType.System_Byte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_Single:
            case SpecialType.System_Double:
            case SpecialType.System_Decimal:
            case SpecialType.System_String:
            case SpecialType.System_DateTime:
                return true;
            case SpecialType.None:
                break;
            default:
                return false;
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            return true;
        }

        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct))
        {
            return false;
        }

        if (type.ContainingNamespace?.ToDisplayString() == "System" &&
            type.Name is "DateTimeOffset" or "TimeSpan" or "Guid" or "DateOnly" or "TimeOnly")
        {
            return true;
        }

        if (type.ContainingNamespace?.ToDisplayString() == "System" && type.Name is "Memory" or "ReadOnlyMemory")
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            var name = contract.OriginalDefinition.ToDisplayString();
            if (name is "System.Collections.IEnumerable" or "System.IComparable" or "System.IComparable<T>" ||
                (name == "System.IEquatable<T>" && contract.TypeArguments[0].SpecialType == SpecialType.System_Object))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsArrayOrList(ITypeSymbol? type) =>
        type is IArrayTypeSymbol { Rank: 1 } ||
        (type is INamedTypeSymbol named && IsType(named.OriginalDefinition, "System.Collections.Generic.List`1"));

    private static bool IsDictionary(ITypeSymbol? type) =>
        type is not null &&
        new[] { type }.Concat(type.AllInterfaces).Any(contract =>
            IsType(contract.OriginalDefinition, "System.Collections.Generic.IDictionary`2") ||
            IsType(contract.OriginalDefinition, "System.Collections.Generic.IReadOnlyDictionary`2"));

    private static bool IsType(ITypeSymbol type, string metadataName)
    {
        var dot = metadataName.LastIndexOf('.');
        return type.MetadataName == metadataName.Substring(dot + 1) && type.ContainingNamespace?.ToDisplayString() == metadataName.Substring(0, dot);
    }

    /// <summary>Binds the rewrite in the static form of its calls, which needs no using directive.</summary>
    private static bool Binds(Call call, Rewrite rewrite)
    {
        var subject = rewrite.Subject is { } index ? call.ArgumentText(call.Written[index]) : call.ReceiverText;
        var arguments = rewrite.Arguments.Select(name => call.ArgumentText(call.Written[name])).ToList();
        if (rewrite.Because is { } because)
        {
            arguments.Add(call.ArgumentText(call.Written[because]));
        }

        var typeArguments = rewrite.TypeArguments ? call.TypeArgumentText : "";
        if (rewrite.Form != "Fluent")
        {
            return BindsAs(call, rewrite, "global::VerificationGlue.VerifySyntax." + rewrite.Form + typeArguments + "(" + (rewrite.Wrap ? "() => " : "") + subject + ")");
        }

        var should = "global::VerificationGlue.Fluent.ShouldExtensions.Should(" + subject + ")";
        if (rewrite.Check == "BeApproximately")
        {
            return BindsAs(call, rewrite, "global::VerificationGlue.Fluent.ApproximateShouldExtensions.BeApproximately(" + string.Join(", ", new[] { should }.Concat(arguments)) + ")");
        }

        // A number has the ordering checks as members. Any other comparable type has them as extension methods.
        return BindsAs(call, rewrite, should + "." + rewrite.Check + typeArguments + "(" + string.Join(", ", arguments) + ")") ||
            (rewrite.Check is "BeGreaterThan" or "BeGreaterThanOrEqualTo" or "BeLessThan" or "BeLessThanOrEqualTo" or "BeInRange" &&
                BindsAs(call, rewrite, "global::VerificationGlue.Fluent.ComparableShouldExtensions." + rewrite.Check + "(" + string.Join(", ", new[] { should }.Concat(arguments)) + ")"));
    }

    private static bool BindsAs(Call call, Rewrite rewrite, string text)
    {
        var expression = SyntaxFactory.ParseExpression(text);
        var symbol = call.Model.GetSpeculativeSymbolInfo(call.Syntax.SpanStart, expression, SpeculativeBindingOption.BindAsExpression).Symbol;
        return symbol is IMethodSymbol bound && bound.Name == rewrite.Check.Substring(rewrite.Check.LastIndexOf('.') + 1);
    }

    /// <summary>A Shouldly call, with the parameters its source names or passes by position.</summary>
    private sealed class Call
    {
        private Call(IInvocationOperation operation, InvocationExpressionSyntax syntax, SemanticModel model, IMethodSymbol method, ExpressionSyntax? receiver, Dictionary<string, int> written, Dictionary<string, IOperation> values)
        {
            Operation = operation;
            Syntax = syntax;
            Model = model;
            Method = method;
            ReceiverSyntax = receiver;
            Written = written;
            Values = values;
        }

        public IInvocationOperation Operation { get; }

        public InvocationExpressionSyntax Syntax { get; }

        public SemanticModel Model { get; }

        /// <summary>The method in its static form, with the receiver as its first parameter.</summary>
        public IMethodSymbol Method { get; }

        public ExpressionSyntax? ReceiverSyntax { get; }

        /// <summary>The index in the argument list of each parameter the source passes.</summary>
        public Dictionary<string, int> Written { get; }

        public Dictionary<string, IOperation> Values { get; }

        public ITypeSymbol TypeArgument => Method.TypeArguments.Length > 0 ? Method.TypeArguments[0] : Method.Parameters[0].Type;

        /// <summary>The static type of the subject as written, before any conversion to the parameter's type.</summary>
        public ITypeSymbol? SubjectType => ReceiverSyntax is { } receiver
            ? Model.GetTypeInfo(receiver).Type
            : null;

        public IOperation? SubjectOperation => ReceiverSyntax is not null
            ? Operation.Arguments[0].Value is IConversionOperation { IsImplicit: true } conversion ? conversion.Operand : Operation.Arguments[0].Value
            : Values.TryGetValue(Method.Parameters[0].Name, out var value) ? value is IConversionOperation { IsImplicit: true } conversion2 ? conversion2.Operand : value : null;

        public ExpressionSyntax? SubjectSyntax => ReceiverSyntax ?? (Written.TryGetValue(Method.Parameters[0].Name, out var index) ? Syntax.ArgumentList.Arguments[index].Expression : null);

        public string ReceiverText => ReceiverSyntax!.ToString();

        public string TypeArgumentText => Syntax.Expression is MemberAccessExpressionSyntax { Name: GenericNameSyntax generic } ? generic.TypeArgumentList.ToString() : "";

        /// <summary>Whether the call's value is read, so the rewrite must give the same value.</summary>
        public bool Used => Syntax.Parent is not ExpressionStatementSyntax;

        public static Call? Read(IInvocationOperation operation, InvocationExpressionSyntax syntax, SemanticModel model)
        {
            var method = operation.TargetMethod.GetConstructedReducedFrom() ?? operation.TargetMethod;
            var written = new Dictionary<string, int>();
            var values = new Dictionary<string, IOperation>();
            foreach (var argument in operation.Arguments)
            {
                if (argument.ArgumentKind == ArgumentKind.DefaultValue || argument.Parameter is null)
                {
                    continue;
                }

                if (argument.ArgumentKind != ArgumentKind.Explicit)
                {
                    return null;
                }

                if (argument.Syntax is ArgumentSyntax written1)
                {
                    written[argument.Parameter.Name] = syntax.ArgumentList.Arguments.IndexOf(written1);
                    values[argument.Parameter.Name] = argument.Value;
                }
            }

            ExpressionSyntax? receiver = null;
            if (method.IsExtensionMethod)
            {
                // Only the reduced form, x.ShouldBe(y), is rewritten.
                if (syntax.Expression is not MemberAccessExpressionSyntax access || written.ContainsKey(method.Parameters[0].Name))
                {
                    return null;
                }

                receiver = access.Expression;
            }
            else if (method.ContainingType.Name != "Should" || syntax.Expression is not MemberAccessExpressionSyntax)
            {
                return null;
            }

            return new Call(operation, syntax, model, method, receiver, written, values);
        }

        public bool Has(params string[] names) => names.Any(Written.ContainsKey);

        public object? Constant(string name) =>
            Values.TryGetValue(name, out var value) && value.ConstantValue.HasValue ? value.ConstantValue.Value : null;

        public bool IsConstant(string name, object expected) => Constant(name) is { } value && value.Equals(expected);

        public string ArgumentText(int index) => Syntax.ArgumentList.Arguments[index].Expression.ToString();

        /// <summary>The item type of a sequence, or null for a string or a type that is not one.</summary>
        public ITypeSymbol? Element(ITypeSymbol? type)
        {
            if (type is null || type.SpecialType == SpecialType.System_String)
            {
                return null;
            }

            if (type is IArrayTypeSymbol array)
            {
                return array.Rank == 1 ? array.ElementType : null;
            }

            foreach (var contract in new[] { type }.Concat(type.AllInterfaces))
            {
                if (contract is INamedTypeSymbol named && IsType(named.OriginalDefinition, "System.Collections.Generic.IEnumerable`1"))
                {
                    return named.TypeArguments[0];
                }
            }

            return null;
        }

        public Rewrite? Fluent(string check, params string[] arguments) =>
            Rewrite.Create(this, "Fluent", check, arguments, subject: null);

        public Rewrite? Throws(string form) =>
            Rewrite.Create(this, form, form, [], subject: ReceiverSyntax is null ? Method.Parameters[0].Name : null)?.WithTypeArguments();
    }

    /// <summary>What the code fix writes in place of a call.</summary>
    private sealed class Rewrite
    {
        private Rewrite(Call call, string form, string check, IReadOnlyList<string> arguments, string? subject)
        {
            CallSite = call;
            Form = form;
            Check = check;
            Arguments = arguments;
            Subject = subject;
            Because = call.Written.ContainsKey(CustomMessage) && call.Values.TryGetValue(CustomMessage, out var message) && !IsNullLiteral(message) ? CustomMessage : null;
        }

        private Call CallSite { get; }

        public string Form { get; }

        public string Check { get; }

        public IReadOnlyList<string> Arguments { get; }

        public string? Subject { get; }

        public string? Because { get; }

        public bool Which { get; private set; }

        public bool Wrap { get; private set; }

        public bool TypeArguments { get; private set; }

        private HashSet<string> Allowed { get; } = [];

        public static Rewrite? Create(Call call, string form, string check, IReadOnlyList<string> arguments, string? subject)
        {
            if (arguments.Any(name => !call.Written.ContainsKey(name)) || (subject is not null && !call.Written.ContainsKey(subject)))
            {
                return null;
            }

            return new Rewrite(call, form, check, arguments, subject);
        }

        public Rewrite Allowing(string name)
        {
            Allowed.Add(name);
            return this;
        }

        public Rewrite WithWhich(bool which)
        {
            Which = which;
            return this;
        }

        public Rewrite WithTypeArguments()
        {
            TypeArguments = true;
            return this;
        }

        public Rewrite WithWrap()
        {
            Wrap = true;
            return this;
        }

        public string Shown()
        {
            var typeArguments = TypeArguments ? CallSite.TypeArgumentText : "";
            if (Form != "Fluent")
            {
                return Form + typeArguments + "(...)";
            }

            return "Should()." + Check + typeArguments + "(" + (Arguments.Count + (Because is null ? 0 : 1) > 0 ? "..." : "") + ")" + (Which ? ".Which" : "");
        }

        /// <summary>Whether the rewrite carries or may drop each parameter the source passes.</summary>
        public bool IsComplete()
        {
            foreach (var name in CallSite.Written.Keys)
            {
                if (!Arguments.Contains(name) && name != Subject && name != Because && name != CustomMessage && !Allowed.Contains(name))
                {
                    return false;
                }
            }

            return true;
        }

        public static bool IsNullLiteral(IOperation value) =>
            (value is IConversionOperation conversion ? conversion.Operand : value) is ILiteralOperation { ConstantValue: { HasValue: true, Value: null } };
    }
}
