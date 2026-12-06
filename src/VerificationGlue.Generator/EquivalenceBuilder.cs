using System.Collections.Generic;
using System.Linq;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Generator;

/// <summary>
/// Finds the types and members that the comparer of a <c>VerifyEquivalent</c> call walks. A class,
/// a struct or a record walks its public instance fields and properties, its base types' included.
/// An array or a list compares its count and then its items in order. A dictionary compares its
/// entries by key, and a set compares its items without order. Everything else compares with
/// <c>Equals</c>: primitives, strings, enums, a type that implements <c>IEquatable&lt;T&gt;</c> and
/// is not a record, any other collection, an interface, a type in a
/// <c>System</c> or <c>Microsoft</c> namespace, a type with no member to walk, and a type the
/// generated code cannot name. An <c>Ignore</c> option leaves a member out, an <c>IgnoreEach</c>
/// option leaves a member of each item of an array or a list out, an <c>Unordered</c>
/// option compares the items of an array or a list without order, and a <c>Tolerance</c> option
/// compares a number or a date within a tolerance. A type below an option gets its
/// own comparer, keyed by the options that reach it, so calls and paths without the option keep the shared one.
/// <para>
/// A call with two types compares a pair of types. When the two are the same type, or one converts
/// to the other, they compare as that type. Otherwise a pair of classes, structs or anonymous types
/// compares each member of the expected type with the member of the same name in the actual type,
/// and a pair of arrays or lists, of sets, or of dictionaries with the same key type compares its
/// items or values in pairs. The comparer of an anonymous type takes <c>object</c> and casts it to
/// the type of an example expression, because an anonymous type has the same type wherever the
/// same member names and types appear in one assembly.
/// </para>
/// <see cref="Unwalked"/> lists the types that fall back to an <c>Equals</c> they do not declare.
/// </summary>
internal sealed class EquivalenceBuilder
{
    private const string Holds = "a number, a TimeSpan, a DateTime or a DateTimeOffset";

    private static readonly SymbolDisplayFormat KeyFormat = SymbolDisplayFormat.FullyQualifiedFormat;

    private readonly Compilation _compilation;
    private readonly List<ComparedType?> _types = new();
    private readonly Dictionary<string, int> _indexes = new();
    private readonly List<UnwalkedType> _unwalked = new();
    private readonly HashSet<ITypeSymbol> _reported = new(SymbolEqualityComparer.Default);
    private readonly SortedDictionary<string, string> _helpers = new(System.StringComparer.Ordinal);

    private EquivalenceBuilder(Compilation compilation) => _compilation = compilation;

    private enum Shape
    {
        Same,
        Converted,
        Members,
        Sequences,
        Sets,
        Dictionaries,
        Equals,
    }

    /// <summary>
    /// The comparer of a <c>VerifyEquivalent</c> call. <paramref name="options"/> is the options
    /// argument of the overload that takes one, read with <paramref name="model"/>. An option that
    /// <see cref="Problems"/> reports is left out.
    /// </summary>
    public static EquivalenceModel Build(IMethodSymbol method, Compilation compilation, ExpressionSyntax? options = null, SemanticModel? model = null)
    {
        var builder = new EquivalenceBuilder(compilation);
        var (actual, expected) = Compared(method);
        var applied = model is null ? new List<PathOption>() : builder.Applied(actual, expected, options, model, new List<OptionProblem>());
        var root = builder.Root(method, applied);
        var (shape, common) = builder.ShapeOf(actual, expected);
        var nameable = builder.Nameable(actual) && builder.Nameable(expected);

        // A call with two types and no comparer keeps the types it can name, so EqualsDifferences
        // compares the values as the type they convert to.
        var generic = !nameable || (root is null && method.TypeArguments.Length == 1);
        var shown = generic ? method.OriginalDefinition : method;
        string? optionsType = null;
        string? entryOptionsType = null;
        if (method.Parameters.Length > 2 && method.Parameters[2].Name == VerifyCalls.OptionsParameter)
        {
            optionsType = shown.Parameters[2].Type.ToDisplayString(TypeNames.Format);
            if (builder.Nameable(expected))
            {
                entryOptionsType = method.Parameters[2].Type.ToDisplayString(TypeNames.Format);
            }
        }

        return new EquivalenceModel(
            method.TypeArguments.Length,
            shown.Parameters[0].Type.ToDisplayString(TypeNames.Format),
            shown.Parameters[1].Type.ToDisplayString(TypeNames.Format),
            generic,
            root,
            new EquatableArray<ComparedType>(builder._types.Where(type => type is not null).Select(type => type!).ToArray()),
            new EquatableArray<string>(builder._helpers.Values.ToArray()),
            optionsType,
            root is not null && applied.Any(option => option.Kind == OptionKind.Tolerance),
            entryOptionsType,
            nameable && shape is Shape.Same or Shape.Converted ? common.ToDisplayString(KeyFormat) : "object");
    }

    /// <summary>
    /// The comparer that the module initializer registers for the pair of types of a <c>VerifyEquivalent</c>
    /// call. It walks the types without options, because it reads the options of each call at run time.
    /// Null when the generated code can neither name one of the types nor write an example of it.
    /// </summary>
    public static Registration? Registration(IMethodSymbol method, Compilation compilation)
    {
        var builder = new EquivalenceBuilder(compilation);
        var (actual, expected) = Compared(method);
        var actualType = builder.Nameable(actual) ? actual.ToDisplayString(KeyFormat) : null;
        var expectedType = builder.Nameable(expected) ? expected.ToDisplayString(KeyFormat) : null;
        var actualExample = actualType is null ? builder.Example(actual) : null;
        var expectedExample = expectedType is null ? builder.Example(expected) : null;
        if ((actualType ?? actualExample) is not { } actualText || (expectedType ?? expectedExample) is not { } expectedText)
        {
            return null;
        }

        var root = builder.Root(method, []);
        var (shape, common) = builder.ShapeOf(actual, expected);
        string? equalsType = null;
        if (root is null && method.TypeArguments.Length == 2 && shape != Shape.Same)
        {
            equalsType = actualType is not null && expectedType is not null && shape == Shape.Converted ? common.ToDisplayString(KeyFormat) : "object";
        }

        return new Registration(
            actualText + ", " + expectedText,
            actualType,
            expectedType,
            actualExample,
            expectedExample,
            root,
            equalsType,
            new EquatableArray<ComparedType>(builder._types.Where(type => type is not null).Select(type => type!).ToArray()),
            new EquatableArray<string>(builder._helpers.Values.ToArray()));
    }

    /// <summary>The options of a <c>VerifyEquivalent</c> call that the comparer does not apply, each with the reason.</summary>
    public static List<OptionProblem> Problems(IMethodSymbol method, Compilation compilation, ExpressionSyntax? options, SemanticModel model)
    {
        var problems = new List<OptionProblem>();
        var (actual, expected) = Compared(method);
        new EquivalenceBuilder(compilation).Applied(actual, expected, options, model, problems);
        return problems;
    }

    /// <summary>
    /// The types that the comparer of a <c>VerifyEquivalent</c> call reaches and cannot walk, where the
    /// type declares no <c>Equals</c>, each once, in the order it reaches them.
    /// </summary>
    public static List<UnwalkedType> Unwalked(IMethodSymbol method, Compilation compilation, ExpressionSyntax? options, SemanticModel model)
    {
        var builder = new EquivalenceBuilder(compilation);
        var (actual, expected) = Compared(method);
        var applied = builder.Applied(actual, expected, options, model, new List<OptionProblem>());
        builder.Root(method, applied);
        return builder._unwalked;
    }

    /// <summary>A method name part that is unique per type: the simple name and a hash of the full name.</summary>
    public static string Key(string simpleName, string fullName)
    {
        unchecked
        {
            var hash = 2166136261u;
            foreach (var character in fullName)
            {
                hash = (hash ^ character) * 16777619u;
            }

            return $"{simpleName}_{hash:x8}";
        }
    }

    private static (ITypeSymbol Actual, ITypeSymbol Expected) Compared(IMethodSymbol method) =>
        (method.TypeArguments[0], method.TypeArguments[method.TypeArguments.Length - 1]);

    private string? Root(IMethodSymbol method, IReadOnlyList<PathOption> options)
    {
        var (actual, expected) = Compared(method);
        return method.TypeArguments.Length == 1 ? Visit(actual, options) : VisitPair(actual, expected, options).Key;
    }

    /// <summary>The options that name a member the comparer reads, with a problem added for each other one.</summary>
    private List<PathOption> Applied(ITypeSymbol actual, ITypeSymbol expected, ExpressionSyntax? options, SemanticModel model, List<OptionProblem> problems)
    {
        var applied = new List<PathOption>();
        foreach (var option in EquivalenceOptionReader.Read(options, model, problems))
        {
            if (Resolve(actual, expected, option, out var tolerance) is { } problem)
            {
                problems.Add(new OptionProblem(problem.InItem ? option.ItemSyntax! : option.Syntax, problem.Reason));
            }
            else
            {
                applied.Add(new PathOption(option.Kind, option.Path, tolerance));
            }
        }

        return applied;
    }

    /// <summary>
    /// Null when the comparer of <paramref name="actualRoot"/> and <paramref name="expectedRoot"/> reads
    /// the member that the option names, or the reason it does not, and whether the reason is about
    /// the member lambda of <c>IgnoreEach</c>. For a <c>Tolerance</c> option it gives how the member compares.
    /// </summary>
    private (string Reason, bool InItem)? Resolve(ITypeSymbol actualRoot, ITypeSymbol expectedRoot, EquivalenceOption option, out ComparedTolerance? tolerance)
    {
        tolerance = null;
        if (option.Kind is OptionKind.Ignore or OptionKind.Tolerance && option.Path.Length == 0)
        {
            return ($"{option.Kind} needs a member, and the lambda names the value itself", false);
        }

        var each = System.Array.IndexOf(option.Path, EquivalenceOption.EachItem);
        var actual = actualRoot;
        var expected = expectedRoot;
        for (var depth = 0; depth < option.Path.Length; depth++)
        {
            var holder = depth == 0 ? "the value" : "'" + EquivalenceOption.Display(option.Path, depth) + "'";
            var name = option.Path[depth];
            var inItem = each >= 0 && depth > each;
            actual = Underlying(actual);
            expected = Underlying(expected);
            var (shape, common) = ShapeOf(actual, expected);
            if (name == EquivalenceOption.EachItem)
            {
                if (shape is Shape.Same or Shape.Converted && Sequence(common) is { } items)
                {
                    actual = expected = items.Item;
                    continue;
                }

                if (shape == Shape.Sequences)
                {
                    actual = Sequence(actual, pair: true)!.Value.Item;
                    expected = Sequence(expected, pair: true)!.Value.Item;
                    continue;
                }

                return ($"{holder} is not an array or a list that the comparer walks", false);
            }

            if (shape is Shape.Same or Shape.Converted)
            {
                if (Sequence(common) is not null || Dictionary(common) is not null || Set(common) is not null)
                {
                    return ($"the comparer compares the items of {holder}, so it does not read '{name}'", inItem);
                }

                if (common is not INamedTypeSymbol named || !Walks(named))
                {
                    return ($"the comparer compares {holder} with Equals, so it does not read '{name}'", inItem);
                }

                var found = MemberType(named, name);
                if (found is null)
                {
                    return ($"'{name}' is not a public field or property that the comparer reads", inItem);
                }

                actual = expected = found;
                continue;
            }

            if (shape is Shape.Sequences or Shape.Sets or Shape.Dictionaries)
            {
                return ($"the comparer compares the items of {holder}, so it does not read '{name}'", inItem);
            }

            if (shape == Shape.Equals)
            {
                return ($"the comparer compares {holder} with Equals, so it does not read '{name}'", inItem);
            }

            var expectedMember = MemberType((INamedTypeSymbol)expected, name);
            if (expectedMember is null)
            {
                return ($"'{name}' is not a public field or property that the comparer reads", inItem);
            }

            var actualMember = MemberType((INamedTypeSymbol)actual, name);
            if (actualMember is null)
            {
                if (option.Kind == OptionKind.Ignore && depth == option.Path.Length - 1)
                {
                    return null;
                }

                return ($"the actual value has no member '{EquivalenceOption.Display(option.Path, depth + 1)}'", inItem);
            }

            actual = actualMember;
            expected = expectedMember;
        }

        if (option.Kind == OptionKind.Unordered)
        {
            var (shape, common) = ShapeOf(actual, expected);
            if (!(shape is Shape.Same or Shape.Converted && Sequence(common) is not null) && shape != Shape.Sequences)
            {
                var name = option.Path.Length == 0 ? "the value" : "'" + EquivalenceOption.Display(option.Path, option.Path.Length) + "'";
                return ($"{name} is not an array or a list that the comparer walks", false);
            }
        }

        if (option.Kind == OptionKind.Tolerance)
        {
            var (compared, reason) = Tolerance(actual, expected, option);
            tolerance = compared;
            return reason is null ? null : (reason, false);
        }

        return null;
    }

    /// <summary>How the member that a <c>Tolerance</c> option names compares, or why it cannot.</summary>
    private (ComparedTolerance? Tolerance, string? Reason) Tolerance(ITypeSymbol actual, ITypeSymbol expected, EquivalenceOption option)
    {
        var name = "'" + EquivalenceOption.Display(option.Path, option.Path.Length) + "'";
        var (shape, common) = ShapeOf(actual, expected);
        if (shape is not (Shape.Same or Shape.Converted))
        {
            return (null, $"{name} has type {Short(expected)}, and Tolerance needs {Holds}");
        }

        var nullable = common is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        var value = Underlying(common);
        var method = option.Method!;
        if (method.IsGenericMethod)
        {
            var given = Underlying(method.TypeArguments[0]);
            if (!Tolerable(value))
            {
                return (null, $"{name} has type {Short(common)}, and Tolerance needs {Holds}");
            }

            ITypeSymbol target;
            if (SymbolEqualityComparer.Default.Equals(given, value) || Converts(given, value))
            {
                target = value;
            }
            else if (Tolerable(given) && Converts(value, given))
            {
                target = given;
            }
            else
            {
                return (null, $"the tolerance has type {Short(given)} and {name} has type {Short(value)}, and neither converts to the other");
            }

            var display = target.ToDisplayString(KeyFormat);
            return (new ComparedTolerance(option.ToleranceIndex, display + (nullable ? "?" : ""), given.ToDisplayString(KeyFormat), display), null);
        }

        var date = Underlying(((INamedTypeSymbol)method.Parameters[0].Type).TypeArguments[1]);
        if (!SymbolEqualityComparer.Default.Equals(date, value))
        {
            return (null, $"{name} has type {Short(common)}, and this Tolerance overload compares a {Short(date)}");
        }

        const string TimeSpan = "global::System.TimeSpan";
        return (new ComparedTolerance(option.ToleranceIndex, date.ToDisplayString(KeyFormat) + (nullable ? "?" : ""), TimeSpan, TimeSpan), null);
    }

    /// <summary>
    /// How a member compares when a <c>Tolerance</c> option names it at run time, or null when the two
    /// member types do not convert to one number, <c>TimeSpan</c>, <c>DateTime</c> or <c>DateTimeOffset</c>.
    /// </summary>
    private ComparedNear? NearOf(ITypeSymbol actual, ITypeSymbol expected)
    {
        var (shape, common) = ShapeOf(actual, expected);
        if (shape is not (Shape.Same or Shape.Converted))
        {
            return null;
        }

        var value = Underlying(common);
        var time = value is INamedTypeSymbol { Name: "TimeSpan" or "DateTime" or "DateTimeOffset", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };
        return time || Tolerable(value)
            ? new ComparedNear(value.ToDisplayString(KeyFormat), !SymbolEqualityComparer.Default.Equals(value, common), !time)
            : null;
    }

    /// <summary>Whether a <c>Tolerance</c> option can compare a value of the type: a number or a <c>TimeSpan</c>.</summary>
    private static bool Tolerable(ITypeSymbol type) =>
        type.SpecialType is SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16 or
            SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 or
            SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal ||
        type is INamedTypeSymbol { Name: "TimeSpan", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    /// <summary>
    /// The key of the comparer for <paramref name="type"/>, or null when it compares with <c>Equals</c>.
    /// <paramref name="options"/> are the options whose paths start at this type.
    /// </summary>
    private string? Visit(ITypeSymbol type, IReadOnlyList<PathOption> options)
    {
        if (Sequence(type) is { } sequence)
        {
            var unordered = options.Any(option => option.Kind == OptionKind.Unordered && option.Path.Length == 0);
            return VisitItems(sequence.Parameter, sequence.Item, sequence.Count, unordered, ItemOptions(options));
        }

        if (Dictionary(type) is { } dictionary)
        {
            return VisitEntries(dictionary);
        }

        if (Set(type) is { } set)
        {
            return VisitItems(set, set.TypeArguments[0], "Count", unordered: true, [], isSet: true);
        }

        if (type is not INamedTypeSymbol named || !Walks(named))
        {
            if (type is INamedTypeSymbol other && !Nameable(other) && EqualsFallback(other) is { } fallback)
            {
                Unwalked(other, fallback, "the generated code cannot name it");
            }

            return null;
        }

        var below = options.Where(option => option.Path.Length > 0).ToList();
        var signature = Signature(below);
        var name = named.ToDisplayString(KeyFormat);
        var key = signature.Length == 0 ? Key(named.Name, name) : Key(named.Name + "Options", name + "|" + signature);
        if (_indexes.ContainsKey(key))
        {
            return key;
        }

        var index = _types.Count;
        _indexes.Add(key, index);
        _types.Add(null);

        var members = new List<ComparedMember>();
        var walked = 0;
        foreach (var (member, memberType) in Members(named))
        {
            walked++;
            if (below.Any(option => option.Kind == OptionKind.Ignore && option.Path.Length == 1 && option.Path[0] == member.Name))
            {
                continue;
            }

            var access = Access(member.Name);
            if (ToleranceOf(below, member.Name) is { } tolerance)
            {
                members.Add(new ComparedMember(member.Name, access, null, false, Tolerance: tolerance));
                continue;
            }

            var (memberKey, isNullable) = Compared(memberType, Below(below, member.Name));
            members.Add(new ComparedMember(member.Name, access, memberKey, isNullable, Near: memberKey is null ? NearOf(memberType, memberType) : null));
        }

        // A type with nothing to walk, such as one that keeps its state in private fields, compares
        // with Equals. Nothing refers to its key yet, because a reference back to it needs a member.
        if (walked == 0)
        {
            _indexes.Remove(key);
            _types.RemoveAt(index);
            if (EqualsFallback(named) is { } fallback)
            {
                Unwalked(named, fallback, $"it has no public field or property and does not implement IEquatable<{named.Name}>");
            }

            return null;
        }

        _types[index] = new ComparedType(key, name, named.IsReferenceType, new EquatableArray<ComparedMember>(members.ToArray()), HasOptions: signature.Length > 0);
        return key;
    }

    /// <summary>
    /// How a pair of values of <paramref name="actual"/> and <paramref name="expected"/> compares:
    /// the key of its comparer or null, and the type argument of <c>Equal</c> when the two types differ.
    /// </summary>
    private PairResult VisitPair(ITypeSymbol actual, ITypeSymbol expected, IReadOnlyList<PathOption> options)
    {
        var (shape, common) = ShapeOf(actual, expected);
        switch (shape)
        {
            case Shape.Same:
                return new PairResult(Visit(actual, options), false, null, null, false);
            case Shape.Converted:
            {
                var display = common.ToDisplayString(KeyFormat);
                return new PairResult(Visit(common, options), false, display, display, false);
            }

            case Shape.Members:
                return new PairResult(VisitMembers((INamedTypeSymbol)actual, (INamedTypeSymbol)expected, options), false, null, null, true);
            case Shape.Sequences:
            {
                var actualItems = Sequence(actual, pair: true)!.Value;
                var expectedItems = Sequence(expected, pair: true)!.Value;
                var unordered = options.Any(option => option.Kind == OptionKind.Unordered && option.Path.Length == 0);
                return new PairResult(VisitPairItems(actualItems.Parameter, actualItems.Item, actualItems.Count, expectedItems.Parameter, expectedItems.Item, expectedItems.Count, unordered, ItemOptions(options), isSet: false), false, null, null, true);
            }

            case Shape.Sets:
            {
                var actualSet = Set(actual, pair: true)!;
                var expectedSet = Set(expected, pair: true)!;
                return new PairResult(VisitPairItems(actualSet, actualSet.TypeArguments[0], "Count", expectedSet, expectedSet.TypeArguments[0], "Count", true, [], isSet: true), false, null, null, true);
            }

            case Shape.Dictionaries:
                return new PairResult(VisitPairEntries(Dictionary(actual, pair: true)!, Dictionary(expected, pair: true)!), false, null, null, true);
            default:
                return new PairResult(null, false, "object", "object", false);
        }
    }

    /// <summary>
    /// The comparer of a member, an item or a value of a pair of types, and whether it is a
    /// <c>Nullable&lt;T&gt;</c> of a walked struct.
    /// </summary>
    private PairResult ComparedPair(ITypeSymbol actual, ITypeSymbol expected, IReadOnlyList<PathOption> options)
    {
        var (shape, common) = ShapeOf(actual, expected);
        if (shape == Shape.Same)
        {
            var (key, nullable) = Compared(actual, options);
            return new PairResult(key, nullable, null, null, false);
        }

        if (shape == Shape.Converted)
        {
            var (key, nullable) = Compared(common, options);
            return new PairResult(key, nullable, common.ToDisplayString(KeyFormat), (nullable ? Underlying(common) : common).ToDisplayString(KeyFormat), false);
        }

        return VisitPair(actual, expected, options);
    }

    /// <summary>
    /// The key of the comparer that compares each member of <paramref name="expected"/> with the
    /// member of the same name in <paramref name="actual"/>.
    /// </summary>
    private string? VisitMembers(INamedTypeSymbol actual, INamedTypeSymbol expected, IReadOnlyList<PathOption> options)
    {
        var below = options.Where(option => option.Path.Length > 0).ToList();
        var signature = Signature(below);
        var fullName = actual.ToDisplayString(KeyFormat) + "~" + expected.ToDisplayString(KeyFormat) + (signature.Length == 0 ? "" : "|" + signature);
        var key = Key(SimpleName(actual) + SimpleName(expected) + (signature.Length == 0 ? "" : "Options"), fullName);
        if (_indexes.ContainsKey(key))
        {
            return key;
        }

        var index = _types.Count;
        _indexes.Add(key, index);
        _types.Add(null);

        var actualMembers = Members(actual).ToDictionary(member => member.Symbol.Name, member => member.Type);
        var members = new List<ComparedMember>();
        foreach (var (member, memberType) in Members(expected))
        {
            if (below.Any(option => option.Kind == OptionKind.Ignore && option.Path.Length == 1 && option.Path[0] == member.Name))
            {
                continue;
            }

            var access = Access(member.Name);
            if (!actualMembers.TryGetValue(member.Name, out var actualType))
            {
                members.Add(new ComparedMember(member.Name, access, null, false, Missing: true));
                continue;
            }

            if (ToleranceOf(below, member.Name) is { } tolerance)
            {
                members.Add(new ComparedMember(member.Name, access, null, false, Tolerance: tolerance));
                continue;
            }

            var compared = ComparedPair(actualType, memberType, Below(below, member.Name));
            members.Add(new ComparedMember(member.Name, access, compared.Key, compared.Nullable, compared.EqualType, Near: compared.Key is null ? NearOf(actualType, memberType) : null));
        }

        _types[index] = new ComparedType(
            key,
            ParameterName(actual),
            actual.IsReferenceType || expected.IsReferenceType,
            new EquatableArray<ComparedMember>(members.ToArray()),
            HasOptions: true,
            ExpectedName: ParameterName(expected),
            ActualExample: ExampleOf(actual),
            ExpectedExample: ExampleOf(expected));
        return key;
    }

    /// <summary>The key of the comparer that compares the items of two different array, list or set types.</summary>
    private string VisitPairItems(ITypeSymbol actual, ITypeSymbol actualItem, string actualCount, ITypeSymbol expected, ITypeSymbol expectedItem, string expectedCount, bool unordered, IReadOnlyList<PathOption> itemOptions, bool isSet)
    {
        var signature = Signature(itemOptions);
        var simpleName = SimpleName(actualItem) + SimpleName(expectedItem) + (isSet ? "Sets" : "Items" + (unordered ? "Unordered" : ""));
        var fullName = actual.ToDisplayString(KeyFormat) + "~" + expected.ToDisplayString(KeyFormat) + (unordered && !isSet ? "|unordered" : "") + (signature.Length == 0 ? "" : "|" + signature);
        var key = Key(simpleName + (signature.Length == 0 ? "" : "Options"), fullName);
        if (_indexes.ContainsKey(key))
        {
            return key;
        }

        var index = _types.Count;
        _indexes.Add(key, index);
        _types.Add(null);

        var compared = ComparedPair(actualItem, expectedItem, itemOptions);
        _types[index] = new ComparedType(
            key,
            ParameterName(actual),
            true,
            new EquatableArray<ComparedMember>([]),
            new ComparedItems(actualCount, compared.Key, compared.Nullable, unordered, isSet, expectedCount, compared.EqualType, compared.Pair, compared.SameType),
            HasOptions: true,
            ExpectedName: ParameterName(expected),
            ActualExample: ExampleOf(actual),
            ExpectedExample: ExampleOf(expected));
        return key;
    }

    /// <summary>The key of the comparer that compares the values of two different dictionary types with the same key type.</summary>
    private string VisitPairEntries(INamedTypeSymbol actual, INamedTypeSymbol expected)
    {
        var key = Key(SimpleName(actual.TypeArguments[1]) + SimpleName(expected.TypeArguments[1]) + "Dictionaries", actual.ToDisplayString(KeyFormat) + "~" + expected.ToDisplayString(KeyFormat));
        if (_indexes.ContainsKey(key))
        {
            return key;
        }

        var index = _types.Count;
        _indexes.Add(key, index);
        _types.Add(null);

        var compared = ComparedPair(actual.TypeArguments[1], expected.TypeArguments[1], []);
        _types[index] = new ComparedType(
            key,
            ParameterName(actual),
            true,
            new EquatableArray<ComparedMember>([]),
            Entries: new ComparedEntries(compared.Key, compared.Nullable, compared.EqualType),
            HasOptions: true,
            ExpectedName: ParameterName(expected),
            ActualExample: ExampleOf(actual),
            ExpectedExample: ExampleOf(expected));
        return key;
    }

    /// <summary>
    /// How a pair of types compares: as one type when they are the same or one converts to the other,
    /// which <c>Common</c> gives, member by member, item by item, or with <c>Equals</c>.
    /// </summary>
    private (Shape Shape, ITypeSymbol Common) ShapeOf(ITypeSymbol actual, ITypeSymbol expected)
    {
        if (SymbolEqualityComparer.Default.Equals(actual, expected))
        {
            return (Shape.Same, actual);
        }

        if (Nameable(actual) && Converts(expected, actual))
        {
            return (Shape.Converted, actual);
        }

        if (Nameable(expected) && Converts(actual, expected))
        {
            return (Shape.Converted, expected);
        }

        if (actual is INamedTypeSymbol actualNamed && expected is INamedTypeSymbol expectedNamed && PairWalks(actualNamed) && PairWalks(expectedNamed))
        {
            return (Shape.Members, expected);
        }

        if (Sequence(actual, pair: true) is not null && Sequence(expected, pair: true) is not null)
        {
            return (Shape.Sequences, expected);
        }

        if (Set(actual, pair: true) is not null && Set(expected, pair: true) is not null)
        {
            return (Shape.Sets, expected);
        }

        if (Dictionary(actual, pair: true) is { } actualDictionary && Dictionary(expected, pair: true) is { } expectedDictionary &&
            SymbolEqualityComparer.Default.Equals(actualDictionary.TypeArguments[0], expectedDictionary.TypeArguments[0]))
        {
            return (Shape.Dictionaries, expected);
        }

        return (Shape.Equals, expected);
    }

    private bool Converts(ITypeSymbol source, ITypeSymbol destination) =>
        _compilation.ClassifyCommonConversion(source, destination).IsImplicit;

    /// <summary>
    /// Whether one side of a pair of different types walks its members: a class, a struct or an
    /// anonymous type with a public field or property, which the generated code can name or write an example of.
    /// </summary>
    private bool PairWalks(INamedTypeSymbol type) =>
        type.TypeKind is TypeKind.Class or TypeKind.Struct &&
        type.SpecialType == SpecialType.None &&
        type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T &&
        !type.IsTupleType &&
        !type.IsRefLikeType &&
        !IsFramework(type) &&
        !type.AllInterfaces.Any(face => face.SpecialType == SpecialType.System_Collections_IEnumerable) &&
        (Nameable(type) || Example(type) is not null) &&
        Members(type).Any();

    /// <summary>The options as text for a comparer key, the same for the same options in any order.</summary>
    private static string Signature(IEnumerable<PathOption> options) =>
        string.Join("|", options.Select(option => Prefix(option) + string.Join(".", option.Path)).Distinct().OrderBy(text => text, System.StringComparer.Ordinal));

    private static string Prefix(PathOption option) => option.Kind switch
    {
        OptionKind.Ignore => "I:",
        OptionKind.Unordered => "U:",
        _ => "T" + option.Tolerance!.Index.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":",
    };

    /// <summary>The options below the item type of an array or a list, without the item step.</summary>
    private static List<PathOption> ItemOptions(IReadOnlyList<PathOption> options) =>
        options
            .Where(option => option.Path.Length > 0 && option.Path[0] == EquivalenceOption.EachItem)
            .Select(option => option with { Path = option.Path.Skip(1).ToArray() })
            .ToList();

    /// <summary>The options below the member <paramref name="name"/>, without the member step.</summary>
    private static List<PathOption> Below(IEnumerable<PathOption> options, string name) =>
        options.Where(option => option.Path[0] == name).Select(option => option with { Path = option.Path.Skip(1).ToArray() }).ToList();

    private static ComparedTolerance? ToleranceOf(IEnumerable<PathOption> options, string name) =>
        options.Where(option => option.Kind == OptionKind.Tolerance && option.Path.Length == 1 && option.Path[0] == name).Select(option => option.Tolerance).LastOrDefault();

    private static string Access(string name) => SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

    /// <summary>The public instance fields and properties that the comparer reads, its base types' included, each name once.</summary>
    private static IEnumerable<(ISymbol Symbol, ITypeSymbol Type)> Members(INamedTypeSymbol type)
    {
        var seen = new HashSet<string>();
        for (var current = type; current is not null && current.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType); current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member.DeclaredAccessibility == Accessibility.Private || (member.IsImplicitlyDeclared && !type.IsAnonymousType) || !seen.Add(member.Name) || MemberType(member) is not { } memberType)
                {
                    continue;
                }

                yield return (member, memberType);
            }
        }
    }

    private static ITypeSymbol? MemberType(INamedTypeSymbol type, string name) =>
        Members(type).Where(member => member.Symbol.Name == name).Select(member => member.Type).FirstOrDefault();

    /// <summary>The comparer key of a member or item type, and whether it is a <c>Nullable&lt;T&gt;</c> of a walked struct.</summary>
    private (string? Key, bool Nullable) Compared(ITypeSymbol type, IReadOnlyList<PathOption> options) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable && Visit(nullable.TypeArguments[0], options) is { } inner
            ? (inner, true)
            : (Visit(type, options), false);

    /// <summary>
    /// The key of the comparer that compares the items of an array or a list, in order unless
    /// <paramref name="unordered"/> is true, or of a set, which <paramref name="isSet"/> marks.
    /// <paramref name="itemOptions"/> are the options whose paths start at the item type.
    /// </summary>
    private string VisitItems(ITypeSymbol parameter, ITypeSymbol item, string count, bool unordered, IReadOnlyList<PathOption> itemOptions, bool isSet = false)
    {
        var name = parameter.ToDisplayString(KeyFormat);
        var simpleName = (item.Name.Length == 0 ? "Item" : item.Name) + (isSet ? "Set" : (parameter is IArrayTypeSymbol ? "Array" : "List") + (unordered ? "Unordered" : ""));
        var fullName = unordered && !isSet ? name + "|unordered" : name;
        var signature = Signature(itemOptions);
        var key = signature.Length == 0 ? Key(simpleName, fullName) : Key(simpleName + "Options", fullName + "|" + signature);
        if (_indexes.ContainsKey(key))
        {
            return key;
        }

        var index = _types.Count;
        _indexes.Add(key, index);
        _types.Add(null);

        var (itemKey, isNullable) = Compared(item, itemOptions);
        _types[index] = new ComparedType(
            key,
            name,
            true,
            new EquatableArray<ComparedMember>([]),
            new ComparedItems(count, itemKey, isNullable, unordered, isSet),
            HasOptions: signature.Length > 0);
        return key;
    }

    /// <summary>The key of the comparer that compares the entries of a dictionary by key.</summary>
    private string VisitEntries(INamedTypeSymbol dictionary)
    {
        var name = dictionary.ToDisplayString(KeyFormat);
        var value = dictionary.TypeArguments[1];
        var key = Key((value.Name.Length == 0 ? "Value" : value.Name) + "Dictionary", name);
        if (_indexes.ContainsKey(key))
        {
            return key;
        }

        var index = _types.Count;
        _indexes.Add(key, index);
        _types.Add(null);

        var (valueKey, isNullable) = Compared(value, []);
        _types[index] = new ComparedType(key, name, true, new EquatableArray<ComparedMember>([]), Entries: new ComparedEntries(valueKey, isNullable));
        return key;
    }

    /// <summary>An option whose path starts at the type being visited.</summary>
    private sealed record PathOption(OptionKind Kind, string[] Path, ComparedTolerance? Tolerance = null);

    /// <summary>
    /// How one member, item or value of a pair compares: the comparer key or null, whether it is a
    /// <c>Nullable&lt;T&gt;</c> of a walked struct, the type argument of <c>Equal</c> and of <c>Same</c>
    /// when the two types differ, and whether the comparer takes two types.
    /// </summary>
    private sealed record PairResult(string? Key, bool Nullable, string? EqualType, string? SameType, bool Pair);

    /// <summary>A type that the comparer compares with <c>Equals</c>, how <c>Equals</c> compares it, and why the comparer cannot walk it.</summary>
    internal sealed record UnwalkedType(string Type, string Fallback, string Reason);

    /// <summary>
    /// The parameter type and the item type of the comparer for a one-dimensional array, or for a
    /// class or interface that implements <c>IReadOnlyList&lt;T&gt;</c> or <c>IList&lt;T&gt;</c>, or
    /// null. A dictionary or a set is not a sequence here, even one that is also a list. With
    /// <paramref name="pair"/>, a type the generated code cannot name counts when it can write an example of it.
    /// </summary>
    private (ITypeSymbol Parameter, ITypeSymbol Item, string Count)? Sequence(ITypeSymbol type, bool pair = false)
    {
        if (!Writable(type, pair))
        {
            return null;
        }

        if (type is IArrayTypeSymbol { IsSZArray: true } array)
        {
            return (array, array.ElementType, "Length");
        }

        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Interface } named ||
            named.SpecialType != SpecialType.None ||
            Interfaces(named).Any(face => face is { Name: "IDictionary" or "IReadOnlyDictionary" or "ISet" or "IReadOnlySet" } && InCollections(face)))
        {
            return null;
        }

        var list = List(named, SpecialType.System_Collections_Generic_IReadOnlyList_T) ?? List(named, SpecialType.System_Collections_Generic_IList_T);
        return list is null || !Writable(list, pair) ? null : (list, list.TypeArguments[0], "Count");
    }

    /// <summary>
    /// The <c>IReadOnlyDictionary&lt;TKey, TValue&gt;</c> or else the <c>IDictionary&lt;TKey, TValue&gt;</c>
    /// that a class or interface is or implements, when it implements just one, or null.
    /// </summary>
    private INamedTypeSymbol? Dictionary(ITypeSymbol type, bool pair = false) => Collection(type, "IReadOnlyDictionary", "IDictionary", 2, pair);

    /// <summary>The <c>IReadOnlySet&lt;T&gt;</c> or else the <c>ISet&lt;T&gt;</c> that a class or interface is or implements, when it implements just one, or null.</summary>
    private INamedTypeSymbol? Set(ITypeSymbol type, bool pair = false) => Dictionary(type, pair) is null ? Collection(type, "IReadOnlySet", "ISet", 1, pair) : null;

    private INamedTypeSymbol? Collection(ITypeSymbol type, string preferred, string other, int arity, bool pair)
    {
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Interface } named || named.SpecialType != SpecialType.None || !Writable(named, pair))
        {
            return null;
        }

        foreach (var name in new[] { preferred, other })
        {
            var found = Interfaces(named)
                .Where(face => face.Name == name && face.Arity == arity && face.ContainingNamespace is { Name: "Generic" } && InCollections(face))
                .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                .ToList();
            if (found.Count > 0)
            {
                return found.Count == 1 && Writable(found[0], pair) ? found[0] : null;
            }
        }

        return null;
    }

    /// <summary>Whether the generated code can name the type, or with <paramref name="pair"/>, write an example of it.</summary>
    private bool Writable(ITypeSymbol type, bool pair) => Nameable(type) || (pair && Example(type) is not null);

    /// <summary>The one list interface of <paramref name="special"/> that the type is or implements, or null.</summary>
    private static INamedTypeSymbol? List(INamedTypeSymbol type, SpecialType special)
    {
        var lists = Interfaces(type).Where(face => face.OriginalDefinition.SpecialType == special).Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToList();
        return lists.Count == 1 ? lists[0] : null;
    }

    private static IEnumerable<INamedTypeSymbol> Interfaces(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Interface ? type.AllInterfaces.Prepend(type) : type.AllInterfaces;

    private static bool InCollections(INamedTypeSymbol type) =>
        type.ContainingNamespace is { Name: "Generic", ContainingNamespace: { Name: "Collections", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } } ||
        type.ContainingNamespace is { Name: "Collections", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    /// <summary>The type of a public instance field or property that the comparer can read, or null.</summary>
    private static ITypeSymbol? MemberType(ISymbol member)
    {
        var type = member switch
        {
            IPropertySymbol
            {
                IsStatic: false,
                IsIndexer: false,
                DeclaredAccessibility: Accessibility.Public,
                GetMethod.DeclaredAccessibility: Accessibility.Public,
                RefKind: RefKind.None,
            } property => property.Type,
            IFieldSymbol
            {
                IsStatic: false,
                IsConst: false,
                DeclaredAccessibility: Accessibility.Public,
                RefKind: RefKind.None,
                IsFixedSizeBuffer: false,
            } field => field.Type,
            _ => null,
        };

        if (type is null or IPointerTypeSymbol or IFunctionPointerTypeSymbol || type.IsRefLikeType || IsObsoleteError(member))
        {
            return null;
        }

        return type;
    }

    private static bool IsObsoleteError(ISymbol member) =>
        member.GetAttributes().Any(attribute =>
            attribute.AttributeClass is { Name: "ObsoleteAttribute", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } &&
            attribute.ConstructorArguments.Length == 2 && attribute.ConstructorArguments[1].Value is true);

    private bool Walks(INamedTypeSymbol type)
    {
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct) ||
            type.SpecialType != SpecialType.None ||
            type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
            type.IsTupleType ||
            type.IsRefLikeType ||
            IsFramework(type) ||
            !Nameable(type) ||
            type.AllInterfaces.Any(face => face.SpecialType == SpecialType.System_Collections_IEnumerable))
        {
            return false;
        }

        return type.IsRecord || !Equatable(type);
    }

    private static bool Equatable(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(face =>
            face is { Name: "IEquatable", Arity: 1, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } &&
            SymbolEqualityComparer.Default.Equals(face.TypeArguments[0], type));

    private static bool OverridesEquals(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType); current = current.BaseType)
        {
            if (current.GetMembers("Equals").OfType<IMethodSymbol>().Any(method => method.IsOverride && method.Parameters.Length == 1 && method.Parameters[0].Type.SpecialType == SpecialType.System_Object))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// How <c>Equals</c> compares a class or struct that the comparer does not walk, when it has no
    /// <c>Equals</c> of its own, or null when it has one or is not such a type.
    /// </summary>
    private static string? EqualsFallback(INamedTypeSymbol type) =>
        type.TypeKind is not (TypeKind.Class or TypeKind.Struct) ||
        type.SpecialType != SpecialType.None ||
        type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
        type.IsRecord ||
        type.IsTupleType ||
        type.IsAnonymousType ||
        type.IsRefLikeType ||
        IsFramework(type) ||
        type.AllInterfaces.Any(face => face.SpecialType == SpecialType.System_Collections_IEnumerable) ||
        Equatable(type) ||
        OverridesEquals(type)
            ? null
            : type.IsReferenceType ? "by reference" : "with ValueType.Equals";

    private void Unwalked(ITypeSymbol type, string fallback, string reason)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            type = nullable.TypeArguments[0];
        }

        if (_reported.Add(type))
        {
            _unwalked.Add(new UnwalkedType(type.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat), fallback, reason));
        }
    }

    private static bool IsFramework(INamedTypeSymbol type)
    {
        var outer = type.ContainingNamespace;
        while (outer is { ContainingNamespace.IsGlobalNamespace: false })
        {
            outer = outer.ContainingNamespace;
        }

        return outer is { Name: "System" or "Microsoft" };
    }

    /// <summary>Whether code in the generated <c>Equivalence</c> class can name the type.</summary>
    private bool Nameable(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => Nameable(array.ElementType),
        INamedTypeSymbol named =>
            named.TypeKind != TypeKind.Error &&
            !named.IsAnonymousType &&
            !named.IsFileLocal &&
            _compilation.IsSymbolAccessibleWithin(named, _compilation.Assembly) &&
            named.TypeArguments.All(Nameable) &&
            (named.ContainingType is null || Nameable(named.ContainingType)),
        _ => false,
    };

    /// <summary>The type a compare method declares for one side: its name, or <c>object</c> when the generated code writes an example of it instead.</summary>
    private string ParameterName(ITypeSymbol type) => Nameable(type) ? type.ToDisplayString(KeyFormat) : "object";

    /// <summary>The example of a type the generated code cannot name, or null for a type it can name.</summary>
    private string? ExampleOf(ITypeSymbol type) => Nameable(type) ? null : Example(type);

    /// <summary>
    /// An expression of the type, which the generated code can write when it cannot name the type:
    /// <c>default(T)</c> for a type it can name, <c>new { A = ... }</c> for an anonymous type of this
    /// assembly, <c>new[] { ... }</c> for an array, and a call of a helper for a generic type with
    /// such a type argument. Null when it can write none.
    /// </summary>
    private string? Example(ITypeSymbol type)
    {
        if (Nameable(type))
        {
            return "default(" + type.ToDisplayString(KeyFormat) + ")";
        }

        switch (type)
        {
            case IArrayTypeSymbol { IsSZArray: true } array:
                return Example(array.ElementType) is { } item ? "new[] { " + item + " }" : null;
            case INamedTypeSymbol { IsAnonymousType: true } anonymous when SymbolEqualityComparer.Default.Equals(anonymous.ContainingAssembly, _compilation.Assembly):
            {
                var parts = new List<string>();
                foreach (var property in anonymous.GetMembers().OfType<IPropertySymbol>())
                {
                    if (Example(property.Type) is not { } value)
                    {
                        return null;
                    }

                    parts.Add(Access(property.Name) + " = " + value);
                }

                return parts.Count == 0 ? "new { }" : "new { " + string.Join(", ", parts) + " }";
            }

            case INamedTypeSymbol { IsGenericType: true, ContainingType: null, TypeKind: not TypeKind.Error, IsFileLocal: false } generic
                when !generic.IsAnonymousType && _compilation.IsSymbolAccessibleWithin(generic.OriginalDefinition, _compilation.Assembly):
            {
                var arguments = generic.TypeArguments.Select(Example).ToList();
                if (arguments.Any(argument => argument is null))
                {
                    return null;
                }

                var definition = generic.OriginalDefinition;
                var display = definition.ToDisplayString(KeyFormat);
                var name = "Of_" + Key(definition.Name, display);
                var parameters = definition.TypeParameters.Select(parameter => parameter.Name).ToList();
                _helpers[name] = $"public static {display} {name}<{string.Join(", ", parameters)}>({string.Join(", ", parameters.Select((parameter, index) => parameter + " _" + index.ToString(System.Globalization.CultureInfo.InvariantCulture)))}) => default;";
                return name + "(" + string.Join(", ", arguments) + ")";
            }

            default:
                return null;
        }
    }

    private static string SimpleName(ITypeSymbol type) => type switch
    {
        INamedTypeSymbol { IsAnonymousType: true } => "Anonymous",
        IArrayTypeSymbol array => SimpleName(array.ElementType) + "Array",
        _ => type.Name.Length == 0 ? "Item" : type.Name,
    };

    private static string Short(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);

    private static ITypeSymbol Underlying(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;
}
