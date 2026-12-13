using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// One <c>[Row]</c> attribute or one combination of <c>[Values]</c>: the row to register, or why it does not
/// match the method (VGT0002). A row with the values of another row and a different <c>DisplayName</c>,
/// <c>Skip</c> or <c>Traits</c> is not registered, and <see cref="SharedUid"/> holds the test ID that the rows
/// share (VGT0001). <see cref="Attribute"/> is the <c>[Row]</c>, the <c>[Values]</c> that does not match, or
/// the first <c>[Values]</c> of the method for a combination. <see cref="Closed"/> is the closed form of a generic
/// method that the row's values give it, and null for a method that is not generic or a row that does not match.
/// </summary>
internal sealed record RowResult(AttributeData Attribute, RowModel? Row, string? Error, string? SharedUid = null, IMethodSymbol? Closed = null);

/// <summary>
/// Reads the <c>[Row]</c> attributes and the <c>[Values]</c> parameter attributes of a test method, and the
/// <c>[Row]</c> attributes of a test class. The generator and <see cref="TestAnalyzer"/> share it, so the rows the
/// build accepts are the rows that are registered.
/// </summary>
internal static class RowReader
{
    public static bool IsRow(AttributeData attribute) => attribute.AttributeClass?.ToDisplayString() == KnownTypes.RowAttribute;

    public static bool IsValues(AttributeData attribute) => attribute.AttributeClass?.ToDisplayString() == KnownTypes.ValuesAttribute;

    /// <summary>The number of leading parameters that a combination of <c>[Values]</c> gives a value: up to the last parameter with <c>[Values]</c>.</summary>
    public static int ValuesWidth(IMethodSymbol method)
    {
        for (var i = method.Parameters.Length - 1; i >= 0; i--)
        {
            if (method.Parameters[i].GetAttributes().Any(IsValues))
            {
                return i + 1;
            }
        }

        return 0;
    }

    /// <summary>
    /// Each <c>[Row]</c> of <paramref name="method"/> in source order, then each combination of its <c>[Values]</c>
    /// lists. A row's test ID is the method's ID followed by its values converted to their parameter types, so it
    /// does not depend on the row's position, its <c>DisplayName</c>, its <c>Skip</c> or its <c>Traits</c>, and a
    /// combination has the ID of a <c>[Row]</c> with its values. The second and later copies of an identical row get
    /// <c>#2</c>, <c>#3</c> and so on. Rows with the same values and different metadata get a
    /// <see cref="RowResult.SharedUid"/> instead, because their order alone would tell them apart. Each row of a
    /// generic method closes it with the type arguments that its values infer, and its values convert to the
    /// parameter types of that closed form.
    /// </summary>
    public static IReadOnlyList<RowResult> Read(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation)
    {
        var rows = new RowCollector(TestDiscovery.Uid(method, testClass), "row");
        foreach (var attribute in method.GetAttributes().Where(IsLiteralRow))
        {
            if (!method.IsGenericMethod)
            {
                rows.Add(attribute, method.Parameters, "the method", compilation);
                continue;
            }

            if (Close(method, RowValues(attribute), compilation, out var closed) is { } error)
            {
                rows.Results.Add(new RowResult(attribute, null, error));
                continue;
            }

            rows.Add(attribute, closed!.Parameters, "the method", compilation, closed, TestDiscovery.Uid(closed, testClass));
        }

        foreach (var (attribute, keys, arguments) in Combinations(method, compilation, rows.Results))
        {
            rows.Add(attribute, keys, arguments, null, null, []);
        }

        return rows.Finish();
    }

    /// <summary>
    /// Each <c>[Row]</c> of the test class <paramref name="type"/> in source order: a class row, whose values go to
    /// the first parameters of the constructor that the runner calls. Its segment is <c>#class-row(...)</c>, with
    /// the same rules for identical rows as <see cref="Read"/>. A <see cref="RowResult.SharedUid"/> is the class's
    /// name followed by the segment.
    /// </summary>
    public static IReadOnlyList<RowResult> ReadClass(INamedTypeSymbol type, Compilation compilation)
    {
        var rows = new RowCollector(TestDiscovery.TypeName(type), "class-row");
        var constructor = type.IsStatic ? null : TestDiscovery.Constructor(type, compilation);
        foreach (var attribute in type.GetAttributes().Where(IsLiteralRow))
        {
            if (constructor is null)
            {
                rows.Results.Add(new RowResult(
                    attribute, null, type.IsStatic ? "is on a static class, which has no constructor to take its values" : "is on a class with no constructor that the runner can call"));
                continue;
            }

            rows.Add(attribute, constructor.Parameters, "the constructor", compilation);
        }

        return rows.Finish();
    }

    /// <summary>The fewest values of a <c>[Row]</c> of the test class <paramref name="type"/>, or 0 when it has none.</summary>
    public static int ClassRowWidth(INamedTypeSymbol type)
    {
        var widths = type.GetAttributes().Where(IsLiteralRow).Select(attribute => attribute.ConstructorArguments[0].IsNull ? 1 : attribute.ConstructorArguments[0].Values.Length).ToList();
        return widths.Count == 0 ? 0 : widths.Min();
    }

    /// <summary>A <c>[Row]</c> whose values the compiler bound to its <c>params</c> array.</summary>
    private static bool IsLiteralRow(AttributeData attribute) =>
        IsRow(attribute) && attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Kind == TypedConstantKind.Array;

    /// <summary>The values of a literal <c>[Row]</c>. A null array is one null value.</summary>
    private static IReadOnlyList<TypedConstant?> RowValues(AttributeData attribute)
    {
        var array = attribute.ConstructorArguments[0];
        return array.IsNull ? [null] : array.Values.Select(value => (TypedConstant?)value).ToArray();
    }

    /// <summary>
    /// The closed form of the generic <paramref name="method"/> that the values of one row give it. Each type
    /// argument is inferred as C# infers it for a call with those values: from the type of each value whose
    /// parameter's type uses the type parameter, and when the values give several types, the one type that each of
    /// them converts to. A parameter of type <c>T?</c> takes <c>T</c> from a value type, and one of type <c>T[]</c>
    /// takes it from the elements of an array. Returns why the values infer no type argument, or one that breaks a
    /// constraint, or null.
    /// </summary>
    private static string? Close(IMethodSymbol method, IReadOnlyList<TypedConstant?> values, Compilation compilation, out IMethodSymbol? closed)
    {
        closed = null;
        var candidates = method.TypeParameters.Select(_ => new List<ITypeSymbol>()).ToArray();
        for (var i = 0; i < values.Count && i < method.Parameters.Length; i++)
        {
            if (values[i] is { IsNull: false, Kind: not TypedConstantKind.Error, Type: { } type })
            {
                Infer(method.Parameters[i].Type, type, candidates);
            }
        }

        var arguments = new ITypeSymbol[candidates.Length];
        foreach (var typeParameter in method.TypeParameters)
        {
            var found = candidates[typeParameter.Ordinal].Distinct<ITypeSymbol>(SymbolEqualityComparer.Default).ToList();
            if (found.Count == 0)
            {
                return $"gives no value from which to infer the type argument {typeParameter.Name}";
            }

            var best = found.Where(candidate => found.All(other => compilation.ClassifyConversion(other, candidate) is { IsImplicit: true, IsUserDefined: false })).ToList();
            if (best.Count != 1)
            {
                return $"gives values of the types {string.Join(" and ", found.Select(Display))} for the type argument {typeParameter.Name}, and none of these types takes the others";
            }

            arguments[typeParameter.Ordinal] = best[0];
        }

        foreach (var typeParameter in method.TypeParameters)
        {
            if (Unsatisfied(typeParameter, arguments, compilation) is { } constraint)
            {
                return $"infers {Display(arguments[typeParameter.Ordinal])} for the type argument {typeParameter.Name}, which breaks the constraint 'where {typeParameter.Name} : {constraint}'";
            }
        }

        closed = method.Construct(arguments);
        return null;
    }

    /// <summary>Adds <paramref name="value"/> to the candidates of each method type parameter that <paramref name="parameter"/> takes from it.</summary>
    private static void Infer(ITypeSymbol parameter, ITypeSymbol value, List<ITypeSymbol>[] candidates)
    {
        switch (parameter)
        {
            case ITypeParameterSymbol { TypeParameterKind: TypeParameterKind.Method } typeParameter:
                candidates[typeParameter.Ordinal].Add(value);
                break;
            case INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable when value.IsValueType:
                Infer(nullable.TypeArguments[0], value, candidates);
                break;
            case IArrayTypeSymbol array when value is IArrayTypeSymbol valueArray && valueArray.Rank == array.Rank:
                Infer(array.ElementType, valueArray.ElementType, candidates);
                break;
        }
    }

    /// <summary>The constraint of <paramref name="typeParameter"/> that its argument in <paramref name="arguments"/> breaks, as C# writes it, or null.</summary>
    private static string? Unsatisfied(ITypeParameterSymbol typeParameter, ITypeSymbol[] arguments, Compilation compilation)
    {
        var argument = arguments[typeParameter.Ordinal];
        var isNullable = argument is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        if (typeParameter.HasReferenceTypeConstraint && !argument.IsReferenceType)
        {
            return "class";
        }

        if (typeParameter.HasUnmanagedTypeConstraint && (!argument.IsUnmanagedType || isNullable))
        {
            return "unmanaged";
        }

        if (typeParameter.HasValueTypeConstraint && (!argument.IsValueType || isNullable))
        {
            return "struct";
        }

        if (typeParameter.HasConstructorConstraint && !argument.IsValueType &&
            !(argument is INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false } type &&
              type.InstanceConstructors.Any(constructor => constructor.Parameters.Length == 0 && constructor.DeclaredAccessibility == Accessibility.Public)))
        {
            return "new()";
        }

        foreach (var constraint in typeParameter.ConstraintTypes)
        {
            var conversion = compilation.ClassifyConversion(argument, Substitute(constraint, arguments, compilation));
            if (!conversion.IsIdentity && !(conversion.IsImplicit && (conversion.IsReference || conversion.IsBoxing)))
            {
                return constraint.ToDisplayString();
            }
        }

        return null;
    }

    /// <summary><paramref name="type"/> with each method type parameter replaced by its argument in <paramref name="arguments"/>.</summary>
    private static ITypeSymbol Substitute(ITypeSymbol type, ITypeSymbol[] arguments, Compilation compilation) =>
        type switch
        {
            ITypeParameterSymbol { TypeParameterKind: TypeParameterKind.Method } typeParameter => arguments[typeParameter.Ordinal],
            IArrayTypeSymbol array => compilation.CreateArrayTypeSymbol(Substitute(array.ElementType, arguments, compilation), array.Rank),
            INamedTypeSymbol { IsGenericType: true } named =>
                named.ConstructedFrom.Construct(named.TypeArguments.Select(argument => Substitute(argument, arguments, compilation)).ToArray()),
            _ => type,
        };

    /// <summary>
    /// The rows of one method or one class, with the occurrence count of each test ID and the rows that share it.
    /// <c>prefix</c> is the test ID part that the segments follow, which a <see cref="RowResult.SharedUid"/> starts
    /// with. A row of a generic method gives the test ID of its closed form instead.
    /// </summary>
    private sealed class RowCollector(string prefix, string segment)
    {
        private readonly Dictionary<string, int> _occurrences = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<RowModel>> _identical = new(StringComparer.Ordinal);

        public List<RowResult> Results { get; } = [];

        /// <summary>
        /// Adds the <c>[Row]</c> <paramref name="attribute"/>, whose values go to the first of <paramref name="parameters"/>.
        /// For a generic method, <paramref name="closed"/> is the closed form that the row runs and <paramref name="uid"/> its test ID.
        /// </summary>
        public void Add(AttributeData attribute, IReadOnlyList<IParameterSymbol> parameters, string owner, Compilation compilation, IMethodSymbol? closed = null, string? uid = null)
        {
            var metadataError = ReadMetadata(attribute, out var displayName, out var skip, out var traits);
            var error = Check(parameters, owner, RowValues(attribute), compilation, out var keys, out var arguments) ?? metadataError;
            if (error is not null)
            {
                Results.Add(new RowResult(attribute, null, error));
                return;
            }

            Add(attribute, keys, arguments, displayName, skip, traits, closed, uid);
        }

        public void Add(
            AttributeData attribute, IReadOnlyList<string> keys, IReadOnlyList<string> arguments, string? displayName, string? skip, EquatableArray<TraitModel> traits,
            IMethodSymbol? closed = null, string? uid = null)
        {
            var key = "#" + segment + "(" + string.Join(",", keys) + ")";
            var fullKey = (uid ?? prefix) + key;
            var occurrence = _occurrences.TryGetValue(fullKey, out var count) ? count + 1 : 1;
            _occurrences[fullKey] = occurrence;
            var row = new RowModel(
                key + (occurrence > 1 ? "#" + occurrence.ToString(CultureInfo.InvariantCulture) : ""),
                arguments.Select(argument => "(object?)(" + argument + ")").ToArray(),
                displayName,
                skip,
                traits);
            Results.Add(new RowResult(attribute, row, null, null, closed));
            if (!_identical.TryGetValue(fullKey, out var identical))
            {
                _identical[fullKey] = identical = [];
            }

            identical.Add(row);
        }

        /// <summary>The results, with each row that shares its values with a row of other metadata replaced by its <see cref="RowResult.SharedUid"/>.</summary>
        public List<RowResult> Finish()
        {
            foreach (var pair in _identical.Where(pair => pair.Value.Skip(1).Any(row => !SameMetadata(row, pair.Value[0]))))
            {
                for (var i = 0; i < Results.Count; i++)
                {
                    if (Results[i].Row is { } row && pair.Value.Contains(row))
                    {
                        Results[i] = new RowResult(Results[i].Attribute, null, null, pair.Key);
                    }
                }
            }

            return Results;
        }
    }

    /// <summary>
    /// Each combination of the <c>[Values]</c> lists of <paramref name="method"/>, with the first parameter's
    /// values changing slowest, as the keys and the arguments of its values. Each holds the method's first
    /// <c>[Values]</c>. When a list does not match its parameter, or a parameter without <c>[Values]</c> comes
    /// before one with it, adds a result with the reason to <paramref name="results"/> and gives no combination.
    /// </summary>
    private static List<(AttributeData Attribute, List<string> Keys, List<string> Arguments)> Combinations(
        IMethodSymbol method, Compilation compilation, List<RowResult> results)
    {
        var width = ValuesWidth(method);
        var combinations = new List<(AttributeData Attribute, List<string> Keys, List<string> Arguments)>();
        if (width == 0)
        {
            return combinations;
        }

        var lists = new List<List<(string Key, string Argument)>>();
        AttributeData? first = null;
        string? missing = null;
        var failed = false;
        for (var i = 0; i < width; i++)
        {
            var parameter = method.Parameters[i];
            if (parameter.GetAttributes().FirstOrDefault(IsValues) is not { } attribute)
            {
                missing ??= parameter.Name;
                continue;
            }

            first ??= attribute;
            var error = Values(parameter, attribute, compilation, out var list);
            if (missing is not null)
            {
                error = $"gives values to the parameter '{parameter.Name}', but the parameter '{missing}' before it has none";
                missing = null;
            }

            if (error is not null)
            {
                results.Add(new RowResult(attribute, null, error));
                failed = true;
                continue;
            }

            lists.Add(list);
        }

        if (failed)
        {
            return combinations;
        }

        combinations.Add((first!, [], []));
        foreach (var list in lists)
        {
            combinations = combinations
                .SelectMany(combination => list.Select(value => (
                    combination.Attribute,
                    new List<string>(combination.Keys) { value.Key },
                    new List<string>(combination.Arguments) { value.Argument })))
                .ToList();
        }

        return combinations;
    }

    /// <summary>
    /// The key and the argument of each value of the <c>[Values]</c> on <paramref name="parameter"/>, in order.
    /// With no values, a <c>bool</c> gives <c>false</c> and <c>true</c>, an enum gives each distinct value of its
    /// members in declaration order, and a nullable one of either adds <c>null</c>. Returns why the values do
    /// not match the parameter, or null.
    /// </summary>
    private static string? Values(IParameterSymbol parameter, AttributeData attribute, Compilation compilation, out List<(string Key, string Argument)> list)
    {
        list = [];
        if (attribute.ConstructorArguments.Length != 1 || attribute.ConstructorArguments[0].Kind != TypedConstantKind.Array)
        {
            return null;
        }

        var array = attribute.ConstructorArguments[0];
        if (array.IsNull || array.Values.Length > 0)
        {
            IReadOnlyList<TypedConstant?> values = array.IsNull ? [null] : array.Values.Select(value => (TypedConstant?)value).ToArray();
            foreach (var value in values)
            {
                List<string> keys = [];
                List<string> arguments = [];
                if (WriteValues([parameter], [value], compilation, keys, arguments) is { } error)
                {
                    return error;
                }

                list.Add((keys[0], arguments[0]));
            }

            return null;
        }

        var target = parameter.Type;
        var nullable = target is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } wrapper ? wrapper.TypeArguments[0] : null;
        var underlying = nullable ?? target;
        if (underlying.SpecialType == SpecialType.System_Boolean)
        {
            list.Add(("System.Boolean:false", "false"));
            list.Add(("System.Boolean:true", "true"));
        }
        else if (underlying is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
        {
            var seen = new HashSet<object>();
            foreach (var field in enumType.GetMembers().OfType<IFieldSymbol>())
            {
                if (!field.HasConstantValue || field.ConstantValue is not { } value || !seen.Add(value))
                {
                    continue;
                }

                if (AttributeMaterializer.WriteEnum(enumType, value, compilation) is not { } text)
                {
                    return $"gives the values of {Display(enumType)}, which the generated registration cannot write";
                }

                list.Add((TestDiscovery.TypeName(enumType) + ":" + Canonical(value), text));
            }
        }

        if (list.Count == 0)
        {
            return $"has no values for the parameter '{parameter.Name}' of type {Display(target)}";
        }

        if (nullable is not null)
        {
            list.Add(("null", "null"));
        }

        return null;
    }

    private static bool SameMetadata(RowModel first, RowModel second) =>
        first.DisplayName == second.DisplayName && first.Skip == second.Skip && first.Traits.Equals(second.Traits);

    /// <summary>
    /// Reads the <c>DisplayName</c>, <c>Skip</c>, <c>Traits</c> and <c>Categories</c> of a <c>[Row]</c>. Each
    /// category is the trait <c>Category=value</c>. Returns why a trait is not written <c>"Name=Value"</c> or a
    /// category is null, or null.
    /// </summary>
    private static string? ReadMetadata(AttributeData attribute, out string? displayName, out string? skip, out EquatableArray<TraitModel> traits)
    {
        displayName = null;
        skip = null;
        traits = [];
        var read = new List<TraitModel>();
        foreach (var named in attribute.NamedArguments)
        {
            switch (named.Key)
            {
                case "DisplayName":
                    displayName = named.Value.Value as string;
                    break;
                case "Skip":
                    skip = named.Value.Value as string;
                    break;
                case "Traits" when named.Value.Kind == TypedConstantKind.Array && !named.Value.IsNull:
                    foreach (var item in named.Value.Values)
                    {
                        var text = item.Value as string;
                        var separator = text?.IndexOf('=') ?? -1;
                        if (separator <= 0)
                        {
                            return $"has the trait {(text is null ? "null" : SymbolDisplay.FormatLiteral(text, quote: true))}, which is not written \"Name=Value\"";
                        }

                        var trait = new TraitModel(text!.Substring(0, separator), text.Substring(separator + 1));
                        if (!read.Contains(trait))
                        {
                            read.Add(trait);
                        }
                    }

                    break;
                case "Categories" when named.Value.Kind == TypedConstantKind.Array && !named.Value.IsNull:
                    foreach (var item in named.Value.Values)
                    {
                        if (item.Value is not string category)
                        {
                            return "has the category null, which is not a category name";
                        }

                        var trait = new TraitModel("Category", category);
                        if (!read.Contains(trait))
                        {
                            read.Add(trait);
                        }
                    }

                    break;
            }
        }

        traits = read.ToArray();
        return null;
    }

    private static string? Check(
        IReadOnlyList<IParameterSymbol> parameters, string owner, IReadOnlyList<TypedConstant?> values, Compilation compilation, out List<string> keys, out List<string> arguments)
    {
        keys = [];
        arguments = [];
        if (values.Count == 0)
        {
            return "has no values";
        }

        if (values.Count > parameters.Count)
        {
            return $"has {values.Count} value{(values.Count == 1 ? "" : "s")}, but {owner} has {parameters.Count} parameter{(parameters.Count == 1 ? "" : "s")}";
        }

        return WriteValues(parameters, values, compilation, keys, arguments);
    }

    /// <summary>
    /// Writes each constant of <paramref name="values"/> as C# of the type of its parameter in
    /// <paramref name="parameters"/>, and its part of a row's test ID. Returns why a value does not
    /// convert, or null when each one does.
    /// </summary>
    internal static string? WriteValues(IReadOnlyList<IParameterSymbol> parameters, IReadOnlyList<TypedConstant?> values, Compilation compilation, List<string> keys, List<string> arguments)
    {
        for (var i = 0; i < values.Count; i++)
        {
            var parameter = parameters[i];
            var target = parameter.Type;
            var underlying = target is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : target;
            var value = values[i];
            if (value is null || value.Value.IsNull)
            {
                if (target.IsValueType && SymbolEqualityComparer.Default.Equals(underlying, target))
                {
                    return $"gives null for the parameter '{parameter.Name}' of type {Display(target)}";
                }

                keys.Add("null");
                arguments.Add("null");
                continue;
            }

            var constant = value.Value;
            if (constant.Kind == TypedConstantKind.Error || constant.Type is not { } source)
            {
                return $"has a value that is not a constant";
            }

            if (Numeric(constant, underlying) is { } converted)
            {
                keys.Add(TestDiscovery.TypeName(underlying) + ":" + Canonical(converted));
                arguments.Add(Literal(converted, underlying.SpecialType));
                continue;
            }

            var conversion = ((CSharpCompilation)compilation).ClassifyConversion(source, target);
            if (!conversion.Exists || !conversion.IsImplicit || conversion.IsUserDefined)
            {
                return $"gives {Shown(constant)} ({Display(source)}) for the parameter '{parameter.Name}' of type {Display(target)}";
            }

            if (AttributeMaterializer.Write(constant, compilation) is not { } text)
            {
                return $"gives {Shown(constant)}, which the generated registration cannot write";
            }

            keys.Add(Key(constant));
            arguments.Add(text);
        }

        return null;
    }

    /// <summary>
    /// A number or character converted to the numeric <paramref name="target"/>, when C# converts the
    /// constant implicitly: a widening conversion, or an <c>int</c> that fits a smaller integer type.
    /// A <c>decimal</c> is returned as a <see cref="decimal"/>, an <c>nint</c> as a <see cref="long"/> and an
    /// <c>nuint</c> as a <see cref="ulong"/>. Null for anything else.
    /// </summary>
    private static object? Numeric(TypedConstant constant, ITypeSymbol target)
    {
        if (constant.Kind != TypedConstantKind.Primitive || constant.Type is not { } source || !IsNumeric(source.SpecialType))
        {
            return null;
        }

        var value = constant.Value!;
        if (target.SpecialType is SpecialType.System_Decimal or SpecialType.System_IntPtr or SpecialType.System_UIntPtr)
        {
            return Native(source.SpecialType, value, target.SpecialType);
        }

        if (!IsNumeric(target.SpecialType))
        {
            return null;
        }

        if (source.SpecialType == target.SpecialType)
        {
            return value;
        }

        if (source.SpecialType == SpecialType.System_Int32 && target.SpecialType is SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_UInt32 or SpecialType.System_UInt64)
        {
            var number = (int)value;
            var fits = target.SpecialType switch
            {
                SpecialType.System_SByte => number is >= sbyte.MinValue and <= sbyte.MaxValue,
                SpecialType.System_Byte => number is >= byte.MinValue and <= byte.MaxValue,
                SpecialType.System_Int16 => number is >= short.MinValue and <= short.MaxValue,
                SpecialType.System_UInt16 => number is >= ushort.MinValue and <= ushort.MaxValue,
                _ => number >= 0,
            };
            return fits ? Convert.ChangeType(value, ClrType(target.SpecialType), CultureInfo.InvariantCulture) : null;
        }

        if (target.SpecialType == SpecialType.System_Char)
        {
            return null;
        }

        var widening = source.SpecialType switch
        {
            SpecialType.System_SByte => target.SpecialType is SpecialType.System_Int16 or SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Single or SpecialType.System_Double,
            SpecialType.System_Byte or SpecialType.System_Char => target.SpecialType is not SpecialType.System_SByte and not SpecialType.System_Byte,
            SpecialType.System_Int16 => target.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Single or SpecialType.System_Double,
            SpecialType.System_UInt16 => target.SpecialType is not SpecialType.System_SByte and not SpecialType.System_Byte and not SpecialType.System_Int16,
            SpecialType.System_Int32 => target.SpecialType is SpecialType.System_Int64 or SpecialType.System_Single or SpecialType.System_Double,
            SpecialType.System_UInt32 => target.SpecialType is SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Single or SpecialType.System_Double,
            SpecialType.System_Int64 or SpecialType.System_UInt64 => target.SpecialType is SpecialType.System_Single or SpecialType.System_Double,
            SpecialType.System_Single => target.SpecialType == SpecialType.System_Double,
            _ => false,
        };

        return widening ? Convert.ChangeType(value, ClrType(target.SpecialType), CultureInfo.InvariantCulture) : null;
    }

    private static object? Native(SpecialType source, object value, SpecialType target)
    {
        if (source is SpecialType.System_Single or SpecialType.System_Double)
        {
            return null;
        }

        if (source == SpecialType.System_Char)
        {
            value = (int)(char)value;
        }

        return target switch
        {
            SpecialType.System_Decimal => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
            SpecialType.System_IntPtr when source is SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_Char =>
                Convert.ToInt64(value, CultureInfo.InvariantCulture),
            SpecialType.System_UIntPtr when source is SpecialType.System_Byte or SpecialType.System_UInt16 or SpecialType.System_UInt32 or SpecialType.System_Char || (source == SpecialType.System_Int32 && (int)value >= 0) =>
                Convert.ToUInt64(value, CultureInfo.InvariantCulture),
            _ => null,
        };
    }

    private static string Literal(object value, SpecialType type) => type switch
    {
        SpecialType.System_Decimal => Canonical(value) + "m",
        SpecialType.System_IntPtr => "(nint)(" + Canonical(value) + ")",
        SpecialType.System_UIntPtr => "(nuint)" + Canonical(value),
        _ => AttributeMaterializer.Primitive(value, type)!,
    };

    private static bool IsNumeric(SpecialType type) => type is
        SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16 or
        SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 or
        SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Char;

    private static Type ClrType(SpecialType type) => type switch
    {
        SpecialType.System_SByte => typeof(sbyte),
        SpecialType.System_Byte => typeof(byte),
        SpecialType.System_Int16 => typeof(short),
        SpecialType.System_UInt16 => typeof(ushort),
        SpecialType.System_Int32 => typeof(int),
        SpecialType.System_UInt32 => typeof(uint),
        SpecialType.System_Int64 => typeof(long),
        SpecialType.System_UInt64 => typeof(ulong),
        SpecialType.System_Single => typeof(float),
        SpecialType.System_Double => typeof(double),
        _ => typeof(char),
    };

    /// <summary>A value with its type, as a row's test ID writes it, such as <c>System.String:"a,b"</c>.</summary>
    private static string Key(TypedConstant constant)
    {
        if (constant.IsNull)
        {
            return "null";
        }

        var type = TestDiscovery.TypeName(constant.Type!);
        switch (constant.Kind)
        {
            case TypedConstantKind.Array:
                return type + ":[" + string.Join(",", constant.Values.Select(Key)) + "]";
            case TypedConstantKind.Type:
                return type + ":typeof(" + TestDiscovery.TypeName((ITypeSymbol)constant.Value!) + ")";
            default:
                return type + ":" + Canonical(constant.Value!);
        }
    }

    private static string Canonical(object value) => value switch
    {
        string text => SymbolDisplay.FormatLiteral(text, quote: true),
        char character => SymbolDisplay.FormatLiteral(character, quote: true),
        bool flag => flag ? "true" : "false",
        float number => number.ToString("R", CultureInfo.InvariantCulture),
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };

    /// <summary>A constant as a message shows it, such as <c>"a,b"</c> or <c>100</c>.</summary>
    internal static string Shown(TypedConstant constant) =>
        constant.Kind == TypedConstantKind.Primitive && constant.Value is { } value ? Canonical(value) : constant.ToCSharpString();

    private static string Display(ITypeSymbol type) => type.ToDisplayString();
}
