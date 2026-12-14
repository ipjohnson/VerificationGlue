using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Migrate.CodeFixes;

/// <summary>
/// Writes TUnit's test attributes as VerificationGlue.Tests attributes. <c>[Test]</c> becomes <c>[VerifyTest]</c>, each
/// <c>[Arguments]</c> becomes a <c>[Row]</c> with its <c>Skip</c>, its <c>DisplayName</c> and its <c>Categories</c>,
/// with the values for a <c>params</c> array parameter collected into one array, <c>[MethodDataSource]</c> becomes a
/// <c>[RowSource]</c> when <c>[RowSource]</c> reads its member as TUnit does,
/// <c>[Skip]</c> becomes the <c>[Skip]</c> of VerificationGlue.Tests, <c>[Property]</c> becomes <c>[Trait]</c> and
/// <c>[Timeout]</c> becomes <c>[TimeLimit]</c>. On the method or the class, <c>[Category]</c> becomes the
/// <c>[Category]</c> of VerificationGlue.Tests, a <c>[RunOn]</c> of one operating system becomes <c>[RunWhen]</c> with
/// its condition, such as <c>[RunWhen&lt;OnLinux&gt;]</c>, and <c>[NotInParallel]</c> becomes the <c>[NotInParallel]</c>
/// of VerificationGlue.Tests with the same keys. Any other TUnit attribute or property, such as
/// <c>[ClassDataSource]</c>, <c>[Repeat]</c>, <c>[Explicit]</c>, a <c>[RunOn]</c> of several systems or <c>Order</c> on
/// <c>[NotInParallel]</c>, or an attribute class derived from a TUnit one, leaves the method without a fix. So does
/// another TUnit attribute on the class, a TUnit attribute on a base class or on a property or field of either, a
/// TUnit interface of the class, a <c>[Before]</c>, <c>[After]</c>,
/// <c>[BeforeEvery]</c> or <c>[AfterEvery]</c> method in the class or a base class, and a body that uses a TUnit type
/// such as <c>TestContext</c>. The calls of TUnit.Assertions, such as <c>await Assert.That(total).IsEqualTo(20)</c>,
/// stay as they are.
/// </summary>
internal sealed class TUnitAttributeMap : IAttributeMap
{
    private const string Core = "TUnit.Core";

    private const string Test = Core + ".TestAttribute";

    private const string Arguments = Core + ".ArgumentsAttribute";

    private const string Skip = Core + ".SkipAttribute";

    private const string Category = Core + ".CategoryAttribute";

    private const string Property = Core + ".PropertyAttribute";

    private const string Timeout = Core + ".TimeoutAttribute";

    private const string NotInParallel = Core + ".NotInParallelAttribute";

    private const string RunOn = Core + ".RunOnAttribute";

    private const string MethodDataSource = Core + ".MethodDataSourceAttribute";

    private const string GenericMethodDataSource = Core + ".MethodDataSourceAttribute<T>";

    private const string EnumerableOfT = "System.Collections.Generic.IEnumerable<T>";

    private const string AsyncEnumerableOfT = "System.Collections.Generic.IAsyncEnumerable<T>";

    private static readonly HashSet<string> Hooks =
    [
        Core + ".BeforeAttribute",
        Core + ".AfterAttribute",
        Core + ".BeforeEveryAttribute",
        Core + ".AfterEveryAttribute",
    ];

    public string Framework => "TUnit";

    public string Namespace => Core;

    public bool HasSameNameInVerificationGlue(INamedTypeSymbol attributeClass) => false;

    public bool LeavesUsesOfItsTypes => true;

    public bool IsClassMarker(INamedTypeSymbol attributeClass) => false;

    public bool DropsArguments(INamedTypeSymbol attributeClass) => attributeClass.ToDisplayString() == RunOn;

    public IReadOnlyList<IReadOnlyList<AttributeSyntax>>? RewriteType(IReadOnlyList<AttributeSyntax> attributes, SemanticModel model, CancellationToken token)
    {
        var rewritten = new List<IReadOnlyList<AttributeSyntax>>();
        foreach (var attribute in attributes)
        {
            var type = TestAttributeCodeFix.AttributeClass(attribute, model, token);
            IReadOnlyList<AttributeSyntax>? replacement = !IsTUnit(type)
                ? [attribute]
                : ClassAttribute(attribute, type?.ToDisplayString(), model, token) is { } written ? [written] : null;
            if (replacement is null)
            {
                return null;
            }

            rewritten.Add(replacement);
        }

        return rewritten;
    }

    public IReadOnlyList<IReadOnlyList<AttributeSyntax>>? Rewrite(
        MethodDeclarationSyntax method, IReadOnlyList<AttributeSyntax> attributes, SemanticModel model, CancellationToken token)
    {
        if (model.GetDeclaredSymbol(method, token) is not { IsGenericMethod: false } symbol ||
            ClassStopsTheFix(symbol.ContainingType, method.Parent as TypeDeclarationSyntax, model, token) ||
            UsesTUnitType(method, model, token))
        {
            return null;
        }

        var classes = attributes.Select(attribute => TestAttributeCodeFix.AttributeClass(attribute, model, token)).ToList();
        var names = classes.Select(type => type?.ToDisplayString()).ToList();
        var data = NUnitAttributeMap.DataParameters(symbol);
        if (names.Count(name => name == Test) != 1 || (data > 0 && !names.Contains(Arguments) && !classes.Any(IsMethodDataSource)))
        {
            return null;
        }

        var written = new List<IReadOnlyList<AttributeSyntax>>();
        for (var index = 0; index < attributes.Count; index++)
        {
            var attribute = attributes[index];
            IReadOnlyList<AttributeSyntax>? replacement = names[index] switch
            {
                Test => attribute.ArgumentList is { Arguments.Count: > 0 }
                    ? null
                    : [SyntaxFactory.Attribute(SyntaxFactory.IdentifierName("VerifyTest")).WithTriviaFrom(attribute)],
                Arguments => Row(attribute, symbol, data, model, token) is { } row ? [row] : null,
                Skip => SkipOf(attribute, model, token) is { } skip ? [skip] : null,
                Category or RunOn or NotInParallel => ClassAttribute(attribute, names[index], model, token) is { } shared ? [shared] : null,
                Property => attribute.ArgumentList is { Arguments: { Count: 2 } pair } &&
                            pair.All(argument => argument.NameEquals is null && argument.NameColon is null && IsString(argument.Expression, model, token))
                    ? [Rename(attribute, "Trait")]
                    : null,
                Timeout => TimeLimit(attribute, model, token) is { } limit ? [limit] : null,
                _ when IsMethodDataSource(classes[index]) => RowSource(attribute, classes[index]!, symbol, data, model, token) is { } source ? [source] : null,
                _ => IsTUnit(classes[index]) ? null : [attribute],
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
    /// The <c>[Row]</c> of an <c>[Arguments]</c>, or null when it sets a property that <c>[Row]</c> does not have, its
    /// <c>DisplayName</c> has a <c>$</c> placeholder, or its values do not fill the method's parameters as a
    /// <c>[Row]</c> does. TUnit collects the values after the other parameters into a last <c>params</c> array
    /// parameter, so the <c>[Row]</c> passes them as one array, such as <c>new string[] { "a", "b" }</c>.
    /// </summary>
    private static AttributeSyntax? Row(AttributeSyntax attribute, IMethodSymbol method, int data, SemanticModel model, CancellationToken token)
    {
        var list = attribute.ArgumentList;
        var positional = list?.Arguments.Where(argument => argument.NameEquals is null).ToList() ?? [];
        IReadOnlyList<AttributeArgumentSyntax>? values = positional.Count > 0 && positional.Count == data && NUnitAttributeMap.Convert(positional, method.Parameters, model, token)
            ? positional
            : ParamsValues(attribute, positional, method, data, model, token);
        if (values is null)
        {
            return null;
        }

        List<AttributeArgumentSyntax> arguments = values == positional ? [] : [.. values];
        foreach (var argument in list?.Arguments ?? default)
        {
            if (argument.NameEquals is null)
            {
                if (values == positional)
                {
                    arguments.Add(argument.WithNameColon(null).WithTriviaFrom(argument));
                }

                continue;
            }

            var value = model.GetConstantValue(argument.Expression, token);
            switch (argument.NameEquals.Name.Identifier.ValueText)
            {
                case "Skip" or "DisplayName" when value is { HasValue: true, Value: null }:
                    break;
                case "Skip" when value is { HasValue: true, Value: string { Length: > 0 } }:
                    arguments.Add(argument);
                    break;
                case "DisplayName" when value is { HasValue: true, Value: string name } && name.IndexOf('$') < 0:
                    arguments.Add(argument);
                    break;
                case "Categories":
                    if (Categories(argument.Expression, model, token) is not { } categories)
                    {
                        return null;
                    }

                    if (categories.Count > 0)
                    {
                        arguments.Add(argument);
                    }

                    break;
                default:
                    return null;
            }
        }

        var argumentList = list ?? SyntaxFactory.AttributeArgumentList();
        var separators = values == positional ? argumentList.Arguments.GetSeparators().Take(arguments.Count - 1) : Commas(arguments.Count - 1);
        return Rename(attribute, "Row").WithArgumentList(argumentList.WithArguments(SyntaxFactory.SeparatedList(arguments, separators)));
    }

    /// <summary>
    /// The values of the <c>[Row]</c> of an <c>[Arguments]</c> for a method whose last parameter is a <c>params</c>
    /// array: the values of the other parameters, then one array of the rest, such as
    /// <c>"a", new string[] { "b", "c" }</c>. With no other parameter, the array goes in <c>new object[] { ... }</c>, which
    /// <c>[Row]</c> takes as its values, so that the array is the one value. Null when the method has no such parameter,
    /// or when a value is null or an array, because TUnit can pass either as the array itself.
    /// </summary>
    private static IReadOnlyList<AttributeArgumentSyntax>? ParamsValues(
        AttributeSyntax attribute, List<AttributeArgumentSyntax> positional, IMethodSymbol method, int data, SemanticModel model, CancellationToken token)
    {
        if (data == 0 ||
            method.Parameters[data - 1] is not { IsParams: true, Type: IArrayTypeSymbol { Rank: 1 } array } ||
            positional.Count < data - 1 ||
            (data > 1 && !NUnitAttributeMap.Convert(positional.Take(data - 1).ToList(), method.Parameters, model, token)))
        {
            return null;
        }

        var rest = positional.Skip(data - 1).Select(argument => argument.Expression).ToList();
        if (rest.Any(value => model.GetConstantValue(value, token) is { HasValue: true, Value: null } ||
                              model.GetTypeInfo(value, token).Type is IArrayTypeSymbol ||
                              !Fits(value, array.ElementType, model, token)))
        {
            return null;
        }

        var element = array.ElementType.ToMinimalDisplayString(model, attribute.SpanStart);
        var values = rest.Count == 0
            ? $"new {element}[0]"
            : $"new {element}[] {{ {string.Join(", ", rest.Select(value => value.WithoutTrivia().ToString()))} }}";
        if (data == 1)
        {
            values = $"new object[] {{ {values} }}";
        }

        return
        [
            .. positional.Take(data - 1).Select(argument => argument.WithNameColon(null).WithTriviaFrom(argument)),
            SyntaxFactory.AttributeArgument(SyntaxFactory.ParseExpression(values)),
        ];
    }

    /// <summary>
    /// The <c>[RowSource]</c> of a <c>[MethodDataSource]</c>, with its member type as <c>MemberType</c> and its
    /// <c>Arguments</c> as the arguments after the member name. Null when it sets another property or names a
    /// constructor parameter, or when <see cref="ReadsAsTUnit"/> is false.
    /// </summary>
    private static AttributeSyntax? RowSource(AttributeSyntax attribute, INamedTypeSymbol type, IMethodSymbol method, int data, SemanticModel model, CancellationToken token)
    {
        var all = attribute.ArgumentList?.Arguments ?? default;
        if (all.Any(argument => argument.NameColon is not null))
        {
            return null;
        }

        var positional = all.Where(argument => argument.NameEquals is null).ToList();
        ExpressionSyntax? memberTypeOf = null;
        ITypeSymbol? memberType = null;
        if (type.IsGenericType)
        {
            if (positional.Count != 1 ||
                (attribute.Name switch { QualifiedNameSyntax qualified => qualified.Right, AliasQualifiedNameSyntax alias => alias.Name, var simple => simple }) is not GenericNameSyntax generic)
            {
                return null;
            }

            memberType = type.TypeArguments[0];
            memberTypeOf = SyntaxFactory.TypeOfExpression(generic.TypeArgumentList.Arguments[0].WithoutTrivia());
        }
        else if (positional.Count == 2 && positional[0].Expression is TypeOfExpressionSyntax typeOf)
        {
            memberType = model.GetTypeInfo(typeOf.Type, token).Type;
            memberTypeOf = typeOf;
        }
        else if (positional.Count != 1)
        {
            return null;
        }

        var name = positional[positional.Count - 1].Expression;
        if (model.GetConstantValue(name, token) is not { HasValue: true, Value: string { Length: > 0 } member })
        {
            return null;
        }

        IReadOnlyList<ExpressionSyntax> arguments = [];
        foreach (var named in all.Where(argument => argument.NameEquals is not null))
        {
            if (named.NameEquals!.Name.Identifier.ValueText != "Arguments" || Elements(named.Expression) is not { } elements)
            {
                return null;
            }

            arguments = elements;
        }

        if (!ReadsAsTUnit(method, memberType, member, arguments, data, model, token))
        {
            return null;
        }

        List<AttributeArgumentSyntax> written =
        [
            SyntaxFactory.AttributeArgument(name.WithoutTrivia()),
            .. arguments.Select(argument => SyntaxFactory.AttributeArgument(argument.WithoutTrivia())),
        ];
        if (memberTypeOf is not null)
        {
            written.Add(SyntaxFactory.AttributeArgument(
                SyntaxFactory.NameEquals(
                    SyntaxFactory.IdentifierName("MemberType"),
                    SyntaxFactory.Token(SyntaxKind.EqualsToken).WithLeadingTrivia(SyntaxFactory.Space).WithTrailingTrivia(SyntaxFactory.Space)),
                null,
                memberTypeOf.WithoutTrivia()));
        }

        return Rename(attribute, "RowSource").WithArgumentList(SyntaxFactory.AttributeArgumentList(SyntaxFactory.SeparatedList(written, Commas(written.Count - 1))));
    }

    /// <summary>
    /// True when <c>[RowSource]</c> reads the member as <c>RowSourceReader</c> of the generator does, so the build
    /// reports no VGT0005, and gives the method the rows that TUnit gives it. The member is the first method, property
    /// or field of the name, in the member type or the test class or the nearest base class that has one, that takes
    /// the arguments. It is static, the generated code can reach it, and it returns <c>IEnumerable&lt;T&gt;</c> or
    /// <c>IAsyncEnumerable&lt;T&gt;</c> but not a <c>string</c>, which TUnit reads as one row. <c>T</c> is a tuple of
    /// the values of the method's data parameters or the value of the one data parameter, and each value converts
    /// implicitly to its parameter. Each value is null, a primitive, a decimal, a string or an enum. A row of other
    /// values, such as TUnit's <c>Func&lt;T&gt;</c> rows or a record, needs <c>DeterministicReplay</c> or a key, which
    /// only the author can give.
    /// </summary>
    private static bool ReadsAsTUnit(
        IMethodSymbol method, ITypeSymbol? memberType, string name, IReadOnlyList<ExpressionSyntax> arguments, int data, SemanticModel model, CancellationToken token)
    {
        if (data == 0 ||
            (memberType is not null && memberType is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct or TypeKind.Interface, IsUnboundGenericType: false }))
        {
            return false;
        }

        if (arguments.Count == 1 && model.GetTypeInfo(arguments[0], token).Type is IArrayTypeSymbol { ElementType.IsReferenceType: true })
        {
            return false;
        }

        var type = (INamedTypeSymbol?)memberType ?? method.ContainingType;
        var members = new List<ISymbol>();
        for (var current = type; current is not null && members.Count == 0; current = current.BaseType)
        {
            members.AddRange(current.GetMembers(name).Where(candidate => candidate is IMethodSymbol { MethodKind: MethodKind.Ordinary } or IPropertySymbol { IsIndexer: false } or IFieldSymbol));
        }

        var compilation = model.Compilation;
        var member = members.FirstOrDefault(candidate => candidate is IMethodSymbol candidateMethod ? Takes(candidateMethod, arguments, model, token) : arguments.Count == 0);
        if (member is not { IsStatic: true } ||
            (member is IMethodSymbol taker && taker.Parameters.Take(arguments.Count).Any(parameter => parameter.IsParams)) ||
            member is IPropertySymbol { GetMethod: null } ||
            !compilation.IsSymbolAccessibleWithin(type, compilation.Assembly) ||
            !compilation.IsSymbolAccessibleWithin(member, compilation.Assembly) ||
            (member is IPropertySymbol { GetMethod: { } getter } && !compilation.IsSymbolAccessibleWithin(getter, compilation.Assembly)))
        {
            return false;
        }

        var returnType = member switch
        {
            IMethodSymbol candidate => candidate.ReturnType,
            IPropertySymbol candidate => candidate.Type,
            _ => ((IFieldSymbol)member).Type,
        };
        if (returnType.SpecialType == SpecialType.System_String || (ElementType(returnType, EnumerableOfT) ?? ElementType(returnType, AsyncEnumerableOfT)) is not { } element)
        {
            return false;
        }

        var parameters = method.Parameters;
        IReadOnlyList<ITypeSymbol> values = element is INamedTypeSymbol { IsTupleType: true } tuple && !Converts(element, parameters[0].Type, compilation)
            ? tuple.TupleElements.Select(field => field.Type).ToList()
            : [element];
        return values.Count == data && values.Select((value, index) => GivesRowId(value) && Converts(value, parameters[index].Type, compilation)).All(fits => fits);
    }

    /// <summary>
    /// True when the generator calls <paramref name="method"/> with the arguments: it is not generic, has no ref, out
    /// or in parameter, and each argument converts to its parameter as <see cref="Fits"/> says.
    /// </summary>
    private static bool Takes(IMethodSymbol method, IReadOnlyList<ExpressionSyntax> arguments, SemanticModel model, CancellationToken token) =>
        !method.IsGenericMethod &&
        method.Parameters.All(parameter => parameter.RefKind == RefKind.None) &&
        arguments.Count >= method.Parameters.Count(parameter => !parameter.IsOptional && !parameter.IsParams) &&
        arguments.Count <= method.Parameters.Length &&
        arguments.Select((argument, index) => Fits(argument, method.Parameters[index].Type, model, token)).All(fits => fits);

    /// <summary>
    /// True when the generator's <c>RowReader</c> converts the constant <paramref name="expression"/> to
    /// <paramref name="target"/>: C# converts it implicitly, and either its type converts or it is a number or a
    /// <c>char</c> that the reader converts by value, such as <c>1</c> for a <c>long</c>. An <c>int</c> 0 converts to an
    /// enum in C# and not in the reader.
    /// </summary>
    private static bool Fits(ExpressionSyntax expression, ITypeSymbol target, SemanticModel model, CancellationToken token)
    {
        var conversion = model.ClassifyConversion(expression, target);
        if (!conversion.Exists || !conversion.IsImplicit || conversion.IsUserDefined)
        {
            return false;
        }

        var underlying = target is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : target;
        return model.GetTypeInfo(expression, token).Type is not { } source ||
               (IsNumber(source.SpecialType) && (IsNumber(underlying.SpecialType) || underlying.SpecialType is SpecialType.System_Decimal or SpecialType.System_IntPtr or SpecialType.System_UIntPtr)) ||
               Converts(source, target, model.Compilation);
    }

    private static bool Converts(ITypeSymbol source, ITypeSymbol target, Compilation compilation) =>
        compilation.ClassifyCommonConversion(source, target) is { Exists: true, IsImplicit: true, IsUserDefined: false };

    private static bool IsNumber(SpecialType type) => type is
        SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16 or
        SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 or
        SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Char;

    /// <summary>
    /// True for a type whose values give a row from a member its test ID: a primitive, a decimal, a string or an
    /// enum, or a nullable one of them. VerificationGlue.Tests fails discovery for a row with another value unless the
    /// source declares <c>DeterministicReplay</c>.
    /// </summary>
    private static bool GivesRowId(ITypeSymbol type)
    {
        var underlying = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;
        return underlying.TypeKind == TypeKind.Enum ||
               IsNumber(underlying.SpecialType) ||
               underlying.SpecialType is SpecialType.System_Boolean or SpecialType.System_Decimal or SpecialType.System_String or SpecialType.System_IntPtr or SpecialType.System_UIntPtr;
    }

    /// <summary>The <c>T</c> of <paramref name="type"/> when it is, or implements, <paramref name="generic"/>.</summary>
    private static ITypeSymbol? ElementType(ITypeSymbol type, string generic)
    {
        foreach (var candidate in new[] { type }.Concat(type.AllInterfaces))
        {
            if (candidate is INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } named && named.ConstructedFrom.ToDisplayString() == generic)
            {
                return named.TypeArguments[0];
            }
        }

        return null;
    }

    /// <summary>The elements of an array written as a collection expression or an array creation, or null for anything else.</summary>
    private static IReadOnlyList<ExpressionSyntax>? Elements(ExpressionSyntax expression) => expression switch
    {
        CollectionExpressionSyntax collection when collection.Elements.All(element => element is ExpressionElementSyntax) =>
            collection.Elements.Cast<ExpressionElementSyntax>().Select(element => element.Expression).ToList(),
        ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions,
        ImplicitArrayCreationExpressionSyntax implicitArray => implicitArray.Initializer.Expressions,
        _ => null,
    };

    /// <summary>The constant strings of <c>Categories</c>, or null when one is not a constant string with text.</summary>
    private static IReadOnlyList<string>? Categories(ExpressionSyntax expression, SemanticModel model, CancellationToken token)
    {
        var elements = Elements(expression) ?? (model.GetConstantValue(expression, token) is { HasValue: true, Value: null } ? [] : null);
        if (elements is null)
        {
            return null;
        }

        var categories = new List<string>();
        foreach (var element in elements)
        {
            if (model.GetConstantValue(element, token) is not { HasValue: true, Value: string { Length: > 0 } category })
            {
                return null;
            }

            categories.Add(category);
        }

        return categories;
    }

    /// <summary>
    /// The attribute of VerificationGlue.Tests that the TUnit attribute <paramref name="name"/> becomes on the method or
    /// the class, or null when it has none.
    /// </summary>
    private static AttributeSyntax? ClassAttribute(AttributeSyntax attribute, string? name, SemanticModel model, CancellationToken token) => name switch
    {
        Category => Single(attribute) is { } category && IsString(category.Expression, model, token) ? WithArgument(Rename(attribute, "Category"), category) : null,
        RunOn => RunWhenOf(attribute, model, token),
        NotInParallel => NotInParallelOf(attribute, model, token),
        _ => null,
    };

    /// <summary>
    /// The <c>[RunWhen]</c> of a <c>[RunOn]</c> of Linux, Windows or macOS alone. TUnit's <c>OS</c> is a flags enum, so a
    /// <c>[RunOn]</c> of several systems runs on each of them and has no fix, and neither does <c>OS.Browser</c>.
    /// </summary>
    private static AttributeSyntax? RunWhenOf(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        var condition = Single(attribute) is { } os && model.GetConstantValue(os.Expression, token) is { HasValue: true, Value: int value }
            ? value switch
            {
                1 => "OnLinux",
                2 => "OnWindows",
                4 => "OnMacOS",
                _ => null,
            }
            : null;
        return condition is null ? null : TestAttributeCodeFix.RunWhen(condition, null).WithTriviaFrom(attribute);
    }

    /// <summary>
    /// The <c>[Skip]</c> of TUnit's <c>[Skip]</c> with a reason that has text. TUnit reports a default reason in place
    /// of a null or empty one, so those have no fix.
    /// </summary>
    private static AttributeSyntax? SkipOf(AttributeSyntax attribute, SemanticModel model, CancellationToken token) =>
        Single(attribute) is { } reason && model.GetConstantValue(reason.Expression, token) is { HasValue: true, Value: string { Length: > 0 } }
            ? WithArgument(Rename(attribute, "Skip"), reason)
            : null;

    /// <summary>The <c>[TimeLimit]</c> of a <c>[Timeout]</c> of a constant <see cref="int"/> above 0.</summary>
    private static AttributeSyntax? TimeLimit(AttributeSyntax attribute, SemanticModel model, CancellationToken token) =>
        Single(attribute) is { } milliseconds &&
        model.GetTypeInfo(milliseconds.Expression, token).Type?.SpecialType == SpecialType.System_Int32 &&
        model.GetConstantValue(milliseconds.Expression, token) is { HasValue: true, Value: int value } &&
        value > 0
            ? WithArgument(Rename(attribute, "TimeLimit"), milliseconds)
            : null;

    /// <summary>
    /// The <c>[NotInParallel]</c> of VerificationGlue.Tests for TUnit's <c>[NotInParallel]</c>, with the key or the
    /// elements of the array of keys as its keys. Null when it sets <c>Order</c>, when a key is not a constant string
    /// with text, or when the array is empty. VerificationGlue.Tests drops an empty key.
    /// </summary>
    private static AttributeSyntax? NotInParallelOf(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        if (attribute.ArgumentList is not { Arguments.Count: > 0 })
        {
            return Rename(attribute, "NotInParallel").WithArgumentList(null);
        }

        if (Single(attribute) is not { } argument)
        {
            return null;
        }

        if (model.GetTypeInfo(argument.Expression, token).Type?.SpecialType == SpecialType.System_String)
        {
            return IsKey(argument.Expression, model, token) ? WithArgument(Rename(attribute, "NotInParallel"), argument) : null;
        }

        var keys = Elements(argument.Expression) ?? [];
        return keys.Count > 0 && keys.All(key => IsKey(key, model, token))
            ? Attribute("NotInParallel", [.. keys]).WithTriviaFrom(attribute)
            : null;
    }

    private static bool IsKey(ExpressionSyntax expression, SemanticModel model, CancellationToken token) =>
        model.GetConstantValue(expression, token) is { HasValue: true, Value: string { Length: > 0 } };

    /// <summary>
    /// True when the class or a base class has a TUnit attribute, a property or field with one, or a method that TUnit
    /// runs before or after its tests, or the class implements a TUnit interface. A <c>[Category]</c>, <c>[RunOn]</c> or
    /// <c>[NotInParallel]</c> that the fix writes, in the attribute lists of <paramref name="declaration"/>, does not count.
    /// </summary>
    private static bool ClassStopsTheFix(INamedTypeSymbol type, TypeDeclarationSyntax? declaration, SemanticModel model, CancellationToken token)
    {
        if (type.AllInterfaces.Any(InTUnit))
        {
            return true;
        }

        for (var current = type; current is { SpecialType: not SpecialType.System_Object }; current = current.BaseType)
        {
            if (current.GetAttributes().Any(attribute => IsTUnit(attribute.AttributeClass) &&
                                                         !(SymbolEqualityComparer.Default.Equals(current, type) && Written(attribute, declaration, model, token))))
            {
                return true;
            }

            foreach (var member in current.GetMembers())
            {
                var stops = member switch
                {
                    IMethodSymbol method => method.GetAttributes().Any(attribute => Inherits(attribute.AttributeClass, Hooks)),
                    IPropertySymbol or IFieldSymbol => member.GetAttributes().Any(attribute => IsTUnit(attribute.AttributeClass)),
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

    /// <summary>True for an attribute in the attribute lists of <paramref name="declaration"/> that <see cref="RewriteType"/> writes.</summary>
    private static bool Written(AttributeData attribute, TypeDeclarationSyntax? declaration, SemanticModel model, CancellationToken token) =>
        declaration is not null &&
        attribute.ApplicationSyntaxReference is { } reference &&
        reference.SyntaxTree == declaration.SyntaxTree &&
        declaration.AttributeLists.Any(list => list.Span.Contains(reference.Span)) &&
        reference.GetSyntax(token) is AttributeSyntax syntax &&
        ClassAttribute(syntax, attribute.AttributeClass?.ToDisplayString(), model, token) is not null;

    /// <summary>
    /// True when a name in the method's body binds to a TUnit type or a member of one, such as <c>TestContext.Current</c>
    /// or <c>Skip.Test</c>. TUnit sets its <c>TestContext</c> and reports its skip exception, and VerificationGlue.Tests does neither.
    /// </summary>
    private static bool UsesTUnitType(MethodDeclarationSyntax method, SemanticModel model, CancellationToken token)
    {
        SyntaxNode? body = (SyntaxNode?)method.Body ?? method.ExpressionBody;
        if (body is null)
        {
            return false;
        }

        foreach (var name in body.DescendantNodes().OfType<SimpleNameSyntax>())
        {
            var info = model.GetSymbolInfo(name, token);
            var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
            var type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
            if (type is not null && InTUnit(type.OriginalDefinition))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsString(ExpressionSyntax expression, SemanticModel model, CancellationToken token) =>
        model.GetConstantValue(expression, token) is { HasValue: true, Value: string };

    /// <summary>The argument of an attribute with one positional argument and nothing else, or null.</summary>
    private static AttributeArgumentSyntax? Single(AttributeSyntax attribute) =>
        attribute.ArgumentList is { Arguments.Count: 1 } list && list.Arguments[0].NameEquals is null ? list.Arguments[0] : null;

    private static AttributeSyntax WithArgument(AttributeSyntax attribute, AttributeArgumentSyntax argument) =>
        attribute.WithArgumentList(attribute.ArgumentList!.WithArguments(SyntaxFactory.SingletonSeparatedList(argument.WithNameColon(null).WithTriviaFrom(argument))));

    private static AttributeSyntax Rename(AttributeSyntax attribute, string name) =>
        attribute.WithName(SyntaxFactory.IdentifierName(name).WithTriviaFrom(attribute.Name));

    private static AttributeSyntax Attribute(string name, params ExpressionSyntax[] arguments) =>
        SyntaxFactory.Attribute(
            SyntaxFactory.IdentifierName(name),
            SyntaxFactory.AttributeArgumentList(SyntaxFactory.SeparatedList(
                arguments.Select(argument => SyntaxFactory.AttributeArgument(argument.WithoutTrivia())),
                Commas(arguments.Length - 1))));

    private static IEnumerable<SyntaxToken> Commas(int count) =>
        Enumerable.Repeat(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space), count);

    private static bool IsMethodDataSource(INamedTypeSymbol? type) =>
        type?.OriginalDefinition.ToDisplayString() is MethodDataSource or GenericMethodDataSource;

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

    /// <summary>True for an attribute class of TUnit, or one that derives from or implements a TUnit type.</summary>
    private static bool IsTUnit(INamedTypeSymbol? type)
    {
        if (type is null)
        {
            return false;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (InTUnit(current))
            {
                return true;
            }
        }

        return type.AllInterfaces.Any(InTUnit);
    }

    /// <summary>True for a type of a TUnit namespace other than TUnit.Assertions, whose calls the fix leaves alone.</summary>
    private static bool InTUnit(INamedTypeSymbol type)
    {
        var name = type.ContainingNamespace?.ToDisplayString() ?? "";
        return (name == "TUnit" || name.StartsWith("TUnit.", System.StringComparison.Ordinal)) &&
               name != "TUnit.Assertions" &&
               !name.StartsWith("TUnit.Assertions.", System.StringComparison.Ordinal);
    }
}
