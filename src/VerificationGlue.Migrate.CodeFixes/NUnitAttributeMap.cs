using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Migrate.CodeFixes;

/// <summary>
/// Writes NUnit's test attributes as VerificationGlue.Tests attributes. <c>[Test]</c> becomes <c>[VerifyTest]</c>, and
/// each <c>[TestCase]</c> becomes a <c>[Row]</c>, with <c>[VerifyTest]</c> before the first when the method has no
/// <c>[Test]</c>. <c>TestName</c>, <c>Ignore</c>, <c>IgnoreReason</c> and <c>Category</c> of a <c>[TestCase]</c> become
/// <c>DisplayName</c>, <c>Skip</c> and <c>Categories</c>. <c>[Ignore]</c> becomes <c>[Skip]</c>,
/// <c>[Timeout]</c> and <c>[CancelAfter]</c> become <c>[TimeLimit]</c>, and <c>[Explicit]</c>, <c>[Repeat]</c> and
/// <c>[Values]</c> keep their names. On the method or the class, <c>[Category]</c> becomes the <c>[Category]</c> of
/// VerificationGlue.Tests and <c>[NonParallelizable]</c> becomes <c>[NotInParallel]</c>.
/// <c>[TestFixture]</c> without arguments on the class is removed. Any other NUnit attribute or property, an attribute
/// class derived from an NUnit one, another NUnit attribute on the class, an NUnit attribute on a base class, and a
/// <c>[SetUp]</c>, <c>[TearDown]</c>, <c>[OneTimeSetUp]</c> or <c>[OneTimeTearDown]</c> method in the
/// class or a base class leave the method without a fix. So does a value that C# does not convert implicitly to its
/// parameter, because NUnit converts more values than <c>[Row]</c> and <c>[Values]</c> accept.
/// </summary>
internal sealed class NUnitAttributeMap : IAttributeMap
{
    private const string Test = "NUnit.Framework.TestAttribute";

    private const string TestCase = "NUnit.Framework.TestCaseAttribute";

    private const string TestFixture = "NUnit.Framework.TestFixtureAttribute";

    private const string Ignore = "NUnit.Framework.IgnoreAttribute";

    private const string Explicit = "NUnit.Framework.ExplicitAttribute";

    private const string Timeout = "NUnit.Framework.TimeoutAttribute";

    private const string CancelAfter = "NUnit.Framework.CancelAfterAttribute";

    private const string Repeat = "NUnit.Framework.RepeatAttribute";

    private const string Values = "NUnit.Framework.ValuesAttribute";

    private const string NonParallelizable = "NUnit.Framework.NonParallelizableAttribute";

    private const string Category = "NUnit.Framework.CategoryAttribute";

    private static readonly HashSet<string> Lifecycle =
    [
        "NUnit.Framework.SetUpAttribute",
        "NUnit.Framework.TearDownAttribute",
        "NUnit.Framework.OneTimeSetUpAttribute",
        "NUnit.Framework.OneTimeTearDownAttribute",
    ];

    public string Framework => "NUnit";

    public string Namespace => "NUnit.Framework";

    public bool HasSameNameInVerificationGlue(INamedTypeSymbol attributeClass) => false;

    public bool LeavesUsesOfItsTypes => false;

    public bool IsClassMarker(INamedTypeSymbol attributeClass) => false;

    public bool DropsArguments(INamedTypeSymbol attributeClass) => false;

    public IReadOnlyList<IReadOnlyList<AttributeSyntax>>? RewriteType(IReadOnlyList<AttributeSyntax> attributes, SemanticModel model, CancellationToken token)
    {
        var written = new List<IReadOnlyList<AttributeSyntax>>();
        foreach (var attribute in attributes)
        {
            var type = TestAttributeCodeFix.AttributeClass(attribute, model, token);
            if (type?.ToDisplayString() == TestFixture && attribute.ArgumentList is not { Arguments.Count: > 0 })
            {
                written.Add([]);
            }
            else if (IsNUnit(type))
            {
                if (ClassAttribute(attribute, type?.ToDisplayString(), model, token) is not { } replacement)
                {
                    return null;
                }

                written.Add([replacement]);
            }
            else
            {
                written.Add([attribute]);
            }
        }

        return written;
    }

    public IReadOnlyList<IReadOnlyList<AttributeSyntax>>? Rewrite(
        MethodDeclarationSyntax method, IReadOnlyList<AttributeSyntax> attributes, SemanticModel model, CancellationToken token)
    {
        if (model.GetDeclaredSymbol(method, token) is not { IsGenericMethod: false } symbol ||
            HasNUnitContext(symbol.ContainingType, method.Parent as TypeDeclarationSyntax, model, token))
        {
            return null;
        }

        var classes = attributes.Select(attribute => TestAttributeCodeFix.AttributeClass(attribute, model, token)).ToList();
        var names = classes.Select(type => type?.ToDisplayString()).ToList();
        var tests = names.Count(name => name == Test);
        var cases = names.Count(name => name == TestCase);
        var data = DataParameters(symbol);
        var valued = method.ParameterList.Parameters.Count(parameter => parameter.AttributeLists
            .SelectMany(list => list.Attributes)
            .Any(attribute => TestAttributeCodeFix.AttributeClass(attribute, model, token)?.ToDisplayString() == Values));
        if (tests + cases == 0 || tests > 1)
        {
            return null;
        }

        if (valued > 0 ? cases > 0 || tests == 0 || valued != data : cases == 0 && data != 0)
        {
            return null;
        }

        var written = new List<IReadOnlyList<AttributeSyntax>>();
        var first = tests == 0;
        for (var index = 0; index < attributes.Count; index++)
        {
            var attribute = attributes[index];
            IReadOnlyList<AttributeSyntax>? replacement;
            switch (names[index])
            {
                case Test:
                    replacement = attribute.ArgumentList is { Arguments.Count: > 0 }
                        ? null
                        : [SyntaxFactory.Attribute(SyntaxFactory.IdentifierName("VerifyTest")).WithTriviaFrom(attribute)];
                    break;
                case TestCase:
                    var row = Row(attribute, symbol, data, model, token);
                    replacement = row is null ? null : first ? [SyntaxFactory.Attribute(SyntaxFactory.IdentifierName("VerifyTest")), row] : [row];
                    first = false;
                    break;
                case Ignore:
                    replacement = Skip(attribute, model, token) is { } skip ? [skip] : null;
                    break;
                case Explicit:
                    replacement = attribute.ArgumentList is { Arguments.Count: > 0 } ? null : [Rename(attribute, "Explicit").WithArgumentList(null)];
                    break;
                case Timeout or CancelAfter:
                    replacement = TimeLimit(attribute, model, token) is { } limit ? [limit] : null;
                    break;
                case Repeat:
                    replacement = RepeatCount(attribute, model, token) is { } repeat ? [repeat] : null;
                    break;
                case NonParallelizable or Category:
                    replacement = ClassAttribute(attribute, names[index], model, token) is { } shared ? [shared] : null;
                    break;
                case Values when attribute.Parent?.Parent is ParameterSyntax parameter && model.GetDeclaredSymbol(parameter, token) is { } target:
                    replacement = ValuesOf(attribute, target, model, token) is { } values ? [values] : null;
                    break;
                default:
                    replacement = IsNUnit(classes[index]) ? null : [attribute];
                    break;
            }

            if (replacement is null)
            {
                return null;
            }

            written.Add(replacement);
        }

        return written;
    }

    /// <summary>
    /// The number of parameters that take a value of a row: all but the <c>CancellationToken</c> parameters without
    /// attributes at the end, which NUnit and VerificationGlue.Tests both fill with the test's token.
    /// </summary>
    internal static int DataParameters(IMethodSymbol method)
    {
        var count = method.Parameters.Length;
        while (count > 0 &&
               method.Parameters[count - 1].Type.ToDisplayString() == "System.Threading.CancellationToken" &&
               method.Parameters[count - 1].GetAttributes().IsEmpty)
        {
            count--;
        }

        return count;
    }

    /// <summary>
    /// The <c>[Row]</c> of a <c>[TestCase]</c>, or null when it sets a property that <c>[Row]</c> does not have, or its
    /// values do not fill the method's parameters as a <c>[Row]</c> does.
    /// </summary>
    private static AttributeSyntax? Row(AttributeSyntax attribute, IMethodSymbol method, int data, SemanticModel model, CancellationToken token)
    {
        var list = attribute.ArgumentList;
        var positional = list?.Arguments.Where(argument => argument.NameEquals is null).ToList() ?? [];
        if (positional.Count == 0 || positional.Count != data || !Convert(positional, method.Parameters, model, token))
        {
            return null;
        }

        var arguments = new List<AttributeArgumentSyntax>();
        var skipped = false;
        foreach (var argument in list!.Arguments)
        {
            if (argument.NameEquals is null)
            {
                arguments.Add(argument.WithNameColon(null).WithTriviaFrom(argument));
                continue;
            }

            var value = model.GetConstantValue(argument.Expression, token);
            if (!value.HasValue)
            {
                return null;
            }

            switch (argument.NameEquals.Name.Identifier.ValueText)
            {
                case "TestName" when value.Value is null:
                    break;
                case "TestName" when value.Value is string name && name.IndexOf('{') < 0:
                    arguments.Add(Named(argument, "DisplayName"));
                    break;
                case "Ignore" or "IgnoreReason" when value.Value is null:
                    break;
                case "Ignore" or "IgnoreReason" when value.Value is string { Length: > 0 } && !skipped:
                    arguments.Add(Named(argument, "Skip"));
                    skipped = true;
                    break;
                case "Category" when value.Value is null:
                    break;
                case "Category" when value.Value is string categories && categories.Split(',').All(category => category.Length > 0):
                    var text = "[" + string.Join(", ", categories.Split(',').Select(category => SyntaxFactory.Literal(category).ToString())) + "]";
                    arguments.Add(Named(argument, "Categories").WithExpression(SyntaxFactory.ParseExpression(text).WithTriviaFrom(argument.Expression)));
                    break;
                case "Explicit" when value.Value is false:
                    break;
                default:
                    return null;
            }
        }

        var separators = list.Arguments.GetSeparators().Take(arguments.Count - 1);
        return Rename(attribute, "Row").WithArgumentList(list.WithArguments(SyntaxFactory.SeparatedList(arguments, separators)));
    }

    /// <summary>The <c>[Skip]</c> of an <c>[Ignore]</c> with a reason and no <c>Until</c>.</summary>
    private static AttributeSyntax? Skip(AttributeSyntax attribute, SemanticModel model, CancellationToken token) =>
        Single(attribute) is { } reason && model.GetConstantValue(reason.Expression, token) is { HasValue: true, Value: string }
            ? WithArgument(Rename(attribute, "Skip"), reason)
            : null;

    /// <summary>The <c>[TimeLimit]</c> of a <c>[Timeout]</c> or a <c>[CancelAfter]</c> with a constant time of 0 or more.</summary>
    private static AttributeSyntax? TimeLimit(AttributeSyntax attribute, SemanticModel model, CancellationToken token) =>
        Single(attribute) is { } milliseconds && model.GetConstantValue(milliseconds.Expression, token) is { HasValue: true, Value: int value } && value >= 0
            ? WithArgument(Rename(attribute, "TimeLimit"), milliseconds)
            : null;

    /// <summary>
    /// The <c>[Repeat]</c> of NUnit's <c>[Repeat]</c> with a constant count of 1 or more. NUnit stops at the first failed
    /// run unless <c>StopOnFailure</c> is false, and VerificationGlue.Tests always stops, so false has no fix.
    /// </summary>
    private static AttributeSyntax? RepeatCount(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        if (attribute.ArgumentList is not { Arguments.Count: > 0 } list ||
            list.Arguments[0] is not { NameEquals: null } count ||
            model.GetConstantValue(count.Expression, token) is not { HasValue: true, Value: int value } ||
            value < 1 ||
            list.Arguments.Skip(1).Any(argument =>
                model.GetConstantValue(argument.Expression, token) is not { HasValue: true, Value: true } ||
                argument.NameEquals is { } name && name.Name.Identifier.ValueText != "StopOnFailure"))
        {
            return null;
        }

        return WithArgument(Rename(attribute, "Repeat"), count);
    }

    /// <summary>
    /// The <c>[Values]</c> of NUnit's <c>[Values]</c> on <paramref name="parameter"/>, or null when a value does not
    /// convert to the parameter or, without values, the parameter is not a <c>bool</c> or an enum whose members have
    /// distinct values. NUnit gives every member of an enum, and VerificationGlue.Tests each distinct value.
    /// </summary>
    private static AttributeSyntax? ValuesOf(AttributeSyntax attribute, IParameterSymbol parameter, SemanticModel model, CancellationToken token)
    {
        var values = Rename(attribute, "Values");
        if (attribute.ArgumentList is not { Arguments.Count: > 0 } list)
        {
            var type = parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : parameter.Type;
            var members = type.TypeKind == TypeKind.Enum ? type.GetMembers().OfType<IFieldSymbol>().Where(field => field.HasConstantValue).Select(field => field.ConstantValue).ToList() : [];
            return type.SpecialType == SpecialType.System_Boolean || members.Count > 0 && members.Distinct().Count() == members.Count
                ? values.WithArgumentList(null)
                : null;
        }

        if (list.Arguments.Any(argument => argument.NameEquals is not null) ||
            !Convert(list.Arguments.ToList(), Enumerable.Repeat(parameter, list.Arguments.Count).ToList(), model, token))
        {
            return null;
        }

        var arguments = list.Arguments.Select(argument => argument.WithNameColon(null).WithTriviaFrom(argument));
        return values.WithArgumentList(list.WithArguments(SyntaxFactory.SeparatedList(arguments, list.Arguments.GetSeparators())));
    }

    /// <summary>
    /// True when C# converts each value implicitly to its parameter. A single array of a reference type has no fix,
    /// because <c>params object?[]</c> spreads it into several values.
    /// </summary>
    internal static bool Convert(IReadOnlyList<AttributeArgumentSyntax> values, IReadOnlyList<IParameterSymbol> parameters, SemanticModel model, CancellationToken token)
    {
        if (values.Count == 1 && model.GetTypeInfo(values[0].Expression, token).Type is IArrayTypeSymbol { ElementType.IsReferenceType: true })
        {
            return false;
        }

        for (var index = 0; index < values.Count; index++)
        {
            var conversion = model.ClassifyConversion(values[index].Expression, parameters[index].Type);
            if (!conversion.Exists || !conversion.IsImplicit || conversion.IsUserDefined)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The attribute of VerificationGlue.Tests that the NUnit attribute <paramref name="name"/> becomes on the method or
    /// the class, or null when it has none. <c>[Category]</c> needs one constant string.
    /// </summary>
    private static AttributeSyntax? ClassAttribute(AttributeSyntax attribute, string? name, SemanticModel model, CancellationToken token) => name switch
    {
        NonParallelizable => Rename(attribute, "NotInParallel").WithArgumentList(null),
        Category => Single(attribute) is { } category && model.GetConstantValue(category.Expression, token) is { HasValue: true, Value: string }
            ? WithArgument(Rename(attribute, "Category"), category)
            : null,
        _ => null,
    };

    /// <summary>
    /// True when the class or a base class has an NUnit attribute other than <c>[TestFixture]</c> without arguments, or
    /// a method that NUnit runs before or after its tests. A <c>[NonParallelizable]</c> or <c>[Category]</c> of the class
    /// in the attribute lists of <paramref name="declaration"/>, which the fix writes as <c>[NotInParallel]</c> and
    /// <c>[Category]</c>, does not count.
    /// </summary>
    private static bool HasNUnitContext(INamedTypeSymbol type, TypeDeclarationSyntax? declaration, SemanticModel model, CancellationToken token)
    {
        for (var current = type; current is { SpecialType: not SpecialType.System_Object }; current = current.BaseType)
        {
            foreach (var attribute in current.GetAttributes())
            {
                var plainFixture = attribute.AttributeClass?.ToDisplayString() == TestFixture &&
                                   attribute.ConstructorArguments.IsEmpty &&
                                   attribute.NamedArguments.IsEmpty;
                var written = SymbolEqualityComparer.Default.Equals(current, type) &&
                              declaration is not null &&
                              attribute.ApplicationSyntaxReference is { } reference &&
                              reference.SyntaxTree == declaration.SyntaxTree &&
                              declaration.AttributeLists.Any(list => list.Span.Contains(reference.Span)) &&
                              reference.GetSyntax(token) is AttributeSyntax syntax &&
                              ClassAttribute(syntax, attribute.AttributeClass?.ToDisplayString(), model, token) is not null;
                if (!plainFixture && !written && IsNUnit(attribute.AttributeClass))
                {
                    return true;
                }
            }

            if (current.GetMembers().Any(member => member.GetAttributes().Any(attribute => Inherits(attribute.AttributeClass, Lifecycle))))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The argument of an attribute with one positional argument and nothing else, or null.</summary>
    private static AttributeArgumentSyntax? Single(AttributeSyntax attribute) =>
        attribute.ArgumentList is { Arguments.Count: 1 } list && list.Arguments[0].NameEquals is null ? list.Arguments[0] : null;

    private static AttributeSyntax WithArgument(AttributeSyntax attribute, AttributeArgumentSyntax argument) =>
        attribute.WithArgumentList(attribute.ArgumentList!.WithArguments(SyntaxFactory.SingletonSeparatedList(argument.WithNameColon(null).WithTriviaFrom(argument))));

    private static AttributeArgumentSyntax Named(AttributeArgumentSyntax argument, string name) =>
        argument.WithNameEquals(argument.NameEquals!.WithName(SyntaxFactory.IdentifierName(name).WithTriviaFrom(argument.NameEquals.Name)));

    private static AttributeSyntax Rename(AttributeSyntax attribute, string name) =>
        attribute.WithName(SyntaxFactory.IdentifierName(name).WithTriviaFrom(attribute.Name));

    private static bool Inherits(INamedTypeSymbol? type, HashSet<string> names)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (names.Contains(current.ToDisplayString()))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True for an attribute class of NUnit, or one that derives from or implements an NUnit type.</summary>
    private static bool IsNUnit(INamedTypeSymbol? type)
    {
        if (type is null)
        {
            return false;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (InNUnit(current))
            {
                return true;
            }
        }

        return type.AllInterfaces.Any(InNUnit);
    }

    private static bool InNUnit(INamedTypeSymbol type)
    {
        var name = type.ContainingNamespace?.ToDisplayString() ?? "";
        return name == "NUnit" || name.StartsWith("NUnit.", System.StringComparison.Ordinal);
    }
}
