using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Migrate.CodeFixes;

/// <summary>
/// Writes MSTest's test attributes as VerificationGlue.Tests attributes. <c>[TestMethod]</c> and <c>[DataTestMethod]</c>
/// become <c>[VerifyTest]</c>, <c>[DataRow]</c> becomes <c>[Row]</c> with <c>DisplayName</c> and with
/// <c>IgnoreMessage</c> as <c>Skip</c>, <c>[Ignore]</c> becomes <c>[Skip]</c> and <c>[Timeout]</c> becomes
/// <c>[TimeLimit]</c>. <c>[TestCategory]</c>, <c>[Owner]</c>, <c>[Priority]</c> and <c>[TestProperty]</c> become the
/// <c>[Trait]</c> that MSTest reports for each. An <c>[OSCondition]</c> that runs the test on Linux, Windows or macOS
/// alone becomes <c>[RunWhen]</c> with its condition, such as <c>[RunWhen&lt;OnLinux&gt;]</c>. The fix removes <c>[TestClass]</c> once no other member of the class
/// has an MSTest attribute. Any other MSTest attribute or property on the method, such as <c>[DynamicData]</c>,
/// <c>[Retry]</c> or an <c>[OSCondition]</c> that excludes systems, or an attribute class derived from an MSTest one, leaves the method without a fix. So does a class
/// whose setup or <c>TestContext</c> VerificationGlue.Tests would not run or set: a class attribute of MSTest other
/// than <c>[TestClass]</c>, or a method with <c>[TestInitialize]</c> or another setup or cleanup attribute, or a
/// <c>TestContext</c> property, field or constructor parameter in the class or a base class.
/// </summary>
internal sealed class MSTestAttributeMap : IAttributeMap
{
    private const string UnitTesting = "Microsoft.VisualStudio.TestTools.UnitTesting";

    private const string TestClass = UnitTesting + ".TestClassAttribute";

    private const string TestMethod = UnitTesting + ".TestMethodAttribute";

    private const string DataTestMethod = UnitTesting + ".DataTestMethodAttribute";

    private const string DataRow = UnitTesting + ".DataRowAttribute";

    private const string Ignore = UnitTesting + ".IgnoreAttribute";

    private const string TestCategory = UnitTesting + ".TestCategoryAttribute";

    private const string Owner = UnitTesting + ".OwnerAttribute";

    private const string Priority = UnitTesting + ".PriorityAttribute";

    private const string TestProperty = UnitTesting + ".TestPropertyAttribute";

    private const string Timeout = UnitTesting + ".TimeoutAttribute";

    private const string OSCondition = UnitTesting + ".OSConditionAttribute";

    private const string OperatingSystems = UnitTesting + ".OperatingSystems";

    private const string ConditionMode = UnitTesting + ".ConditionMode";

    private const string TestContext = UnitTesting + ".TestContext";

    private static readonly HashSet<string> SetupAndCleanup =
    [
        UnitTesting + ".TestInitializeAttribute",
        UnitTesting + ".TestCleanupAttribute",
        UnitTesting + ".ClassInitializeAttribute",
        UnitTesting + ".ClassCleanupAttribute",
        UnitTesting + ".AssemblyInitializeAttribute",
        UnitTesting + ".AssemblyCleanupAttribute",
        UnitTesting + ".GlobalTestInitializeAttribute",
        UnitTesting + ".GlobalTestCleanupAttribute",
    ];

    public string Framework => "MSTest";

    public string Namespace => UnitTesting;

    public bool HasSameNameInVerificationGlue(INamedTypeSymbol attributeClass) => false;

    public bool LeavesUsesOfItsTypes => false;

    public bool IsClassMarker(INamedTypeSymbol attributeClass) => attributeClass.ToDisplayString() == TestClass;

    public bool DropsArguments(INamedTypeSymbol attributeClass) => attributeClass.ToDisplayString() == OSCondition;

    public IReadOnlyList<IReadOnlyList<AttributeSyntax>>? RewriteType(IReadOnlyList<AttributeSyntax> attributes, SemanticModel model, CancellationToken token) =>
        attributes.Select(attribute => (IReadOnlyList<AttributeSyntax>)[attribute]).ToList();

    public IReadOnlyList<IReadOnlyList<AttributeSyntax>>? Rewrite(
        MethodDeclarationSyntax declaration, IReadOnlyList<AttributeSyntax> attributes, SemanticModel model, CancellationToken token)
    {
        if (model.GetDeclaredSymbol(declaration, token) is not { } method ||
            ClassStopsTheFix(method.ContainingType))
        {
            return null;
        }

        var classes = attributes.Select(attribute => TestAttributeCodeFix.AttributeClass(attribute, model, token)).ToList();
        var names = classes.Select(type => type?.ToDisplayString()).ToList();
        if (names.Count(name => name is TestMethod or DataTestMethod) != 1)
        {
            return null;
        }

        var written = new List<IReadOnlyList<AttributeSyntax>>();
        for (var index = 0; index < attributes.Count; index++)
        {
            var attribute = attributes[index];
            IReadOnlyList<AttributeSyntax>? replacement = names[index] switch
            {
                TestMethod or DataTestMethod => Arguments(attribute).Count == 0
                    ? [SyntaxFactory.Attribute(SyntaxFactory.IdentifierName("VerifyTest")).WithTriviaFrom(attribute)]
                    : null,
                DataRow => Row(attribute, model, token) is { } row ? [row] : null,
                Ignore => Skip(attribute, model, token) is { } skip ? [skip] : null,
                TestCategory => Trait(attribute, "TestCategory"),
                Owner => Trait(attribute, "Owner"),
                Priority => PriorityTrait(attribute, model, token),
                TestProperty => Arguments(attribute) is { Count: 2 } arguments && arguments.All(argument => argument.NameEquals is null)
                    ? [attribute.WithName(SyntaxFactory.IdentifierName("Trait").WithTriviaFrom(attribute.Name))]
                    : null,
                Timeout => TimeLimit(attribute, model, token),
                OSCondition => RunWhen(attribute, model, token),
                _ => IsMSTest(classes[index]) ? null : [attribute],
            };
            if (replacement is null)
            {
                return null;
            }

            written.Add(replacement);
        }

        return written;
    }

    /// <summary>
    /// True when the class has an MSTest attribute other than <c>[TestClass]</c>, or the class or a base class has a
    /// setup or cleanup method of MSTest or a <c>TestContext</c> that MSTest sets.
    /// </summary>
    private static bool ClassStopsTheFix(INamedTypeSymbol type)
    {
        if (type.GetAttributes().Any(attribute => attribute.AttributeClass is { } attributeClass &&
                                                   attributeClass.ToDisplayString() != TestClass &&
                                                   IsMSTest(attributeClass)))
        {
            return true;
        }

        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                var stops = member switch
                {
                    IMethodSymbol { MethodKind: MethodKind.Constructor } constructor => constructor.Parameters.Any(parameter => IsTestContext(parameter.Type)),
                    IMethodSymbol other => other.GetAttributes().Any(attribute => SetupAndCleanup.Contains(attribute.AttributeClass?.ToDisplayString() ?? "")),
                    IPropertySymbol property => IsTestContext(property.Type),
                    IFieldSymbol field => IsTestContext(field.Type),
                    _ => false,
                };
                if (stops)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsTestContext(ITypeSymbol type) => type.ToDisplayString().TrimEnd('?') == TestContext;

    /// <summary>
    /// The <c>[Row]</c> of a <c>[DataRow]</c>, or null when it sets a property that <c>[Row]</c> does not have or its one
    /// value is an array, which MSTest and <c>[Row]</c> do not spread the same way.
    /// </summary>
    private static AttributeSyntax? Row(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        var row = attribute.WithName(SyntaxFactory.IdentifierName("Row").WithTriviaFrom(attribute.Name));
        if (attribute.ArgumentList is not { } list)
        {
            return row;
        }

        var values = list.Arguments.Where(argument => argument.NameEquals is null).ToList();
        if (values.Count == 1 &&
            (values[0].Expression is CollectionExpressionSyntax || model.GetTypeInfo(values[0].Expression, token).Type is IArrayTypeSymbol))
        {
            return null;
        }

        var arguments = new List<AttributeArgumentSyntax>();
        foreach (var argument in list.Arguments)
        {
            switch (argument.NameEquals?.Name.Identifier.ValueText)
            {
                case null:
                    arguments.Add(argument.WithNameColon(null).WithTriviaFrom(argument));
                    break;
                case "DisplayName":
                    arguments.Add(argument);
                    break;
                case "IgnoreMessage":
                    arguments.Add(argument.WithNameEquals(argument.NameEquals.WithName(
                        SyntaxFactory.IdentifierName("Skip").WithTriviaFrom(argument.NameEquals.Name))));
                    break;
                default:
                    return null;
            }
        }

        if (arguments.Count == 0)
        {
            return row.WithArgumentList(null);
        }

        var separators = list.Arguments.GetSeparators().Take(arguments.Count - 1);
        return row.WithArgumentList(list.WithArguments(SyntaxFactory.SeparatedList(arguments, separators)));
    }

    /// <summary>
    /// The <c>[Skip]</c> of an <c>[Ignore]</c>. MSTest reports an <c>[Ignore]</c> without a message with an empty one, so
    /// that becomes <c>[Skip("")]</c>.
    /// </summary>
    private static AttributeSyntax? Skip(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        var arguments = Arguments(attribute);
        if (arguments.Count == 0)
        {
            return Attribute("Skip", Literal("")).WithTriviaFrom(attribute);
        }

        if (arguments.Count > 1 || arguments[0].NameEquals is { } name && name.Name.Identifier.ValueText != "IgnoreMessage")
        {
            return null;
        }

        var reason = model.GetConstantValue(arguments[0].Expression, token) is { HasValue: true, Value: null } ? Literal("") : arguments[0].Expression;
        return Attribute("Skip", reason).WithTriviaFrom(attribute);
    }

    /// <summary>The <c>[Trait(name, value)]</c> of an attribute whose one argument is the value.</summary>
    private static IReadOnlyList<AttributeSyntax>? Trait(AttributeSyntax attribute, string name)
    {
        var arguments = Arguments(attribute);
        return arguments.Count == 1 && arguments[0].NameEquals is null
            ? [Attribute("Trait", Literal(name), arguments[0].Expression).WithTriviaFrom(attribute)]
            : null;
    }

    /// <summary><c>[Trait("Priority", "n")]</c>, with the text MSTest reports for the priority.</summary>
    private static IReadOnlyList<AttributeSyntax>? PriorityTrait(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        var arguments = Arguments(attribute);
        if (arguments.Count != 1 || arguments[0].NameEquals is not null ||
            model.GetConstantValue(arguments[0].Expression, token) is not { HasValue: true, Value: int priority })
        {
            return null;
        }

        return [Attribute("Trait", Literal("Priority"), Literal(priority.ToString(CultureInfo.InvariantCulture))).WithTriviaFrom(attribute)];
    }

    /// <summary>
    /// The <c>[TimeLimit]</c> of a <c>[Timeout]</c> of a constant <see cref="int"/> above 0. MSTest fails a test with a
    /// timeout of 0 or less, so that gets no fix. <c>CooperativeCancellation</c> is dropped, because
    /// <c>[TimeLimit]</c> cancels the test's token and fails the test at the limit either way.
    /// </summary>
    private static IReadOnlyList<AttributeSyntax>? TimeLimit(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        ExpressionSyntax? limit = null;
        foreach (var argument in Arguments(attribute))
        {
            if (argument.NameEquals is null)
            {
                limit = argument.Expression;
            }
            else if (argument.NameEquals.Name.Identifier.ValueText != "CooperativeCancellation" ||
                     model.GetConstantValue(argument.Expression, token) is not { HasValue: true, Value: bool })
            {
                return null;
            }
        }

        if (limit is null ||
            model.GetTypeInfo(limit, token).Type?.SpecialType != SpecialType.System_Int32 ||
            model.GetConstantValue(limit, token) is not { HasValue: true, Value: int milliseconds } ||
            milliseconds <= 0)
        {
            return null;
        }

        return [Attribute("TimeLimit", limit).WithTriviaFrom(attribute)];
    }

    /// <summary>
    /// The <c>[RunWhen]</c> of an <c>[OSCondition]</c> in the mode <c>Include</c> of Linux, Windows or macOS alone, with
    /// its <c>IgnoreMessage</c> as the reason. <c>OperatingSystems</c> is a flags enum, so an <c>[OSCondition]</c> of
    /// several systems runs on each of them and has no fix, and neither does <c>FreeBSD</c> or <c>Exclude</c>.
    /// </summary>
    private static IReadOnlyList<AttributeSyntax>? RunWhen(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        int? systems = null;
        ExpressionSyntax? reason = null;
        foreach (var argument in Arguments(attribute))
        {
            var value = model.GetConstantValue(argument.Expression, token);
            if (!value.HasValue)
            {
                return null;
            }

            if (argument.NameEquals is { } name)
            {
                if (name.Name.Identifier.ValueText != "IgnoreMessage")
                {
                    return null;
                }

                reason = value.Value is null ? null : argument.Expression;
                continue;
            }

            switch (model.GetTypeInfo(argument.Expression, token).ConvertedType?.ToDisplayString())
            {
                case ConditionMode when value.Value is 0:
                    break;
                case OperatingSystems when value.Value is int os:
                    systems = os;
                    break;
                default:
                    return null;
            }
        }

        var condition = systems switch
        {
            1 => "OnLinux",
            2 => "OnMacOS",
            4 => "OnWindows",
            _ => null,
        };
        return condition is null ? null : [TestAttributeCodeFix.RunWhen(condition, reason).WithTriviaFrom(attribute)];
    }

    private static SeparatedSyntaxList<AttributeArgumentSyntax> Arguments(AttributeSyntax attribute) => attribute.ArgumentList?.Arguments ?? default;

    private static LiteralExpressionSyntax Literal(string text) =>
        SyntaxFactory.LiteralExpression(SyntaxKind.StringLiteralExpression, SyntaxFactory.Literal(text));

    private static AttributeSyntax Attribute(string name, params ExpressionSyntax[] arguments) =>
        SyntaxFactory.Attribute(
            SyntaxFactory.IdentifierName(name),
            SyntaxFactory.AttributeArgumentList(SyntaxFactory.SeparatedList(
                arguments.Select(argument => SyntaxFactory.AttributeArgument(argument.WithoutTrivia())),
                Enumerable.Repeat(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space), arguments.Length - 1))));

    /// <summary>True for an attribute class of MSTest, or one that derives from or implements an MSTest type.</summary>
    private static bool IsMSTest(INamedTypeSymbol? type)
    {
        if (type is null)
        {
            return false;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (InMSTest(current))
            {
                return true;
            }
        }

        return type.AllInterfaces.Any(InMSTest);
    }

    private static bool InMSTest(INamedTypeSymbol type)
    {
        var name = type.ContainingNamespace?.ToDisplayString() ?? "";
        return name == UnitTesting || name.StartsWith(UnitTesting + ".", System.StringComparison.Ordinal);
    }
}
