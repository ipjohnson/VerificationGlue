using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CSharpAuthor;
using CSharpAuthor.Collections;
using CSharpAuthor.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// One type that gets a generated JSON writer. An <see cref="WriterKind.Object"/> writer writes <see cref="Members"/>
/// in declaration order. An <see cref="WriterKind.Items"/> writer writes the items through <see cref="Collection"/>,
/// the fully qualified collection interface that gives them and their count.
/// </summary>
internal sealed record WriterModel(string Key, ITypeDefinition Type, EquatableArray<WriterMemberModel> Members, WriterKind Kind = WriterKind.Object, string? Collection = null);

internal enum WriterKind
{
    Object,
    Items,
    Task,
}

/// <summary>
/// One member a writer writes. <see cref="Read"/> is true for a property, whose getter can throw, and
/// <see cref="Redact"/> for a member that <c>[Redact]</c> marks.
/// </summary>
internal sealed record WriterMemberModel(string Name, bool Read, bool Redact);

/// <summary>A class marked <c>[ValueWriter]</c> and the type its <c>IValueWriter&lt;T&gt;</c> writes.</summary>
internal sealed record UserWriterModel(ITypeDefinition Writer, ITypeDefinition Value);

/// <summary>
/// Finds the types that get a JSON writer: the types of a test's parameters except mocks and fakes, the types of
/// the fields of its class and the class's base classes, and the types of their members to the depth limit of
/// the JSON file. The walk stops at the edge of the user's code, the .NET shared framework, and goes on into the
/// type arguments of a framework type, such as the item type of a list.
/// </summary>
internal static class ValueWriterDiscovery
{
    /// <summary>The depth limit of the JSON file of a record. A member deeper than this is never written.</summary>
    public const int DepthLimit = 8;

    public const string ValueWriterAttribute = "VerificationGlue.ValueWriterAttribute";
    private const string DoNotWriteAttribute = "VerificationGlue.DoNotWriteAttribute";
    private const string RedactAttribute = "VerificationGlue.RedactAttribute";
    private const string IValueWriter = "VerificationGlue.IValueWriter<T>";
    private const string TrackSyntax = "VerificationGlue.Tests.TrackSyntax";
    private const string Generate = "VerificationGlue.Data.Generate";

    /// <summary>The writers for the parameters of <paramref name="method"/> and the fields of <paramref name="testClass"/>.</summary>
    public static EquatableArray<WriterModel> ForTest(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation)
    {
        var roots = new List<ITypeSymbol>();
        roots.AddRange(Parameters(method.Parameters));
        if (!method.IsStatic && TestDiscovery.Constructor(testClass, compilation) is { } constructor)
        {
            roots.AddRange(Parameters(constructor.Parameters));
        }

        for (var type = testClass; type is not null && type.Locations.Any(location => location.IsInSource); type = type.BaseType)
        {
            roots.AddRange(type.GetMembers().OfType<IFieldSymbol>().Where(field => !field.IsConst).Select(field => field.Type));
        }

        return Walked(roots, compilation);
    }

    /// <summary>
    /// True for a call named <c>Track</c>, <c>CaptureValue</c>, <c>DiffValue</c>, <c>A</c>, <c>Many</c>, <c>Populate</c>, <c>EachInvalid</c> or <c>Pairwise</c>,
    /// before binding says whose it is.
    /// </summary>
    public static bool IsWrittenCall(InvocationExpressionSyntax invocation) =>
        (invocation.Expression switch
        {
            SimpleNameSyntax name => name.Identifier.ValueText,
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            _ => null,
        }) is "Track" or "CaptureValue" or "DiffValue" or "A" or "Many" or "Populate" or "EachInvalid" or "Pairwise";

    /// <summary>
    /// The writers for the first type argument of a call to <c>TrackSyntax.Track</c>, <c>TrackSyntax.CaptureValue</c> or
    /// <c>TrackSyntax.DiffValue</c>, whose value the record writes, or of a call to <c>Generate.A</c>, <c>Generate.Many</c>
    /// or <c>Generate.Populate</c>, whose value the <c>generated</c> section of the record writes. The second type
    /// argument of a keyed call is the type of the key, which is not written. A case of <c>Generate.EachInvalid</c> or
    /// <c>Generate.Pairwise</c> is in the <c>generated</c> section too.
    /// </summary>
    public static EquatableArray<WriterModel> ForCall(InvocationExpressionSyntax invocation, SemanticModel model, CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol { TypeArguments.Length: 1 or 2 } method ||
            method.ContainingType?.ToDisplayString() is not (TrackSyntax or Generate) ||
            (method.ContainingType.ToDisplayString() == Generate && (method.TypeArguments.Length != 1 || method.TypeArguments[0] is ITypeParameterSymbol)))
        {
            return System.Array.Empty<WriterModel>();
        }

        return Walked([method.TypeArguments[0]], model.Compilation);
    }

    private static EquatableArray<WriterModel> Walked(IEnumerable<ITypeSymbol> roots, Compilation compilation)
    {
        var walk = new Walk(compilation);
        foreach (var root in roots)
        {
            walk.Visit(root, 1);
        }

        return walk.Found.Values.ToArray();
    }

    /// <summary>The writer and value type of a class marked <c>[ValueWriter]</c>, or null when it cannot be created with <c>new()</c>.</summary>
    public static UserWriterModel? UserWriter(INamedTypeSymbol type, Compilation compilation)
    {
        if (type.IsAbstract || type.IsStatic || type.TypeParameters.Length > 0 ||
            !compilation.IsSymbolAccessibleWithin(type, compilation.Assembly) ||
            !type.InstanceConstructors.Any(constructor => constructor.Parameters.Length == 0 && compilation.IsSymbolAccessibleWithin(constructor, compilation.Assembly)))
        {
            return null;
        }

        var writes = type.AllInterfaces.FirstOrDefault(face => face.OriginalDefinition.ToDisplayString() == IValueWriter);
        return writes is null ? null : new UserWriterModel(type.GetTypeDefinition(), writes.TypeArguments[0].GetTypeDefinition());
    }

    private static IEnumerable<ITypeSymbol> Parameters(IEnumerable<IParameterSymbol> parameters) =>
        parameters.Where(parameter => !TestDiscovery.IsMock(parameter) && !TestDiscovery.IsFake(parameter)).Select(parameter => parameter.Type);

    /// <summary>True for a type of the .NET shared framework, by the assembly name rule the runtime uses.</summary>
    public static bool IsFramework(ITypeSymbol type) =>
        type.ContainingAssembly is null || IsFramework(type.ContainingAssembly.Identity.Name);

    public static bool IsFramework(string assembly) =>
        assembly is "System" or "mscorlib" or "netstandard" or "WindowsBase" ||
        assembly.StartsWith("System.", System.StringComparison.Ordinal) ||
        assembly.StartsWith("Microsoft.", System.StringComparison.Ordinal);

    /// <summary>The packages of VerificationGlue write their own types, such as a mock or the test context.</summary>
    private static bool IsOurs(ITypeSymbol type) =>
        Packages.Contains(type.ContainingAssembly?.Identity.Name ?? "") ||
        type.ContainingNamespace?.ToDisplayString() is { } name &&
        (Packages.Contains(name) || (name.EndsWith(".Generated", System.StringComparison.Ordinal) && Packages.Contains(name.Substring(0, name.Length - ".Generated".Length))));

    private static readonly HashSet<string> Packages = new(System.StringComparer.Ordinal)
    {
        "VerificationGlue",
        "VerificationGlue.Mocks",
        "VerificationGlue.Tests",
        "VerificationGlue.Tests.AspNetCore",
        "VerificationGlue.Tests.DependencyInjection",
    };

    private sealed class Walk(Compilation compilation)
    {
        private readonly Dictionary<string, int> _depths = new(System.StringComparer.Ordinal);
        private Dictionary<(string Type, string Member), bool>? _assemblyRules;

        public SortedDictionary<string, WriterModel> Found { get; } = new(System.StringComparer.Ordinal);

        public void Visit(ITypeSymbol type, int depth)
        {
            if (depth > DepthLimit)
            {
                return;
            }

            switch (type)
            {
                case IArrayTypeSymbol array:
                    Visit(array.ElementType, depth + 1);
                    return;
                case not INamedTypeSymbol:
                    return;
            }

            var named = (INamedTypeSymbol)type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
            if (named.IsUnboundGenericType || named.TypeKind == TypeKind.Error)
            {
                return;
            }

            var key = named.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            if (IsFramework(named) || IsOurs(named))
            {
                if (!IsOurs(named) && Nameable(named) && Special(named, key) is { } special)
                {
                    Found[key] = special;
                }

                // A collection or a task adds a level for its items; a nullable value type does not.
                var inner = named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? depth : depth + 1;
                foreach (var argument in named.TypeArguments)
                {
                    Visit(argument, inner);
                }

                return;
            }

            if (!Writable(named))
            {
                return;
            }

            // A collection of the user's own is written as an array and not as an object of its members.
            if (named.AllInterfaces.Any(face => face.SpecialType == SpecialType.System_Collections_IEnumerable))
            {
                if (Special(named, key) is { } special)
                {
                    Found[key] = special;
                }

                foreach (var sequence in named.AllInterfaces.Where(face => face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T))
                {
                    Visit(sequence.TypeArguments[0], depth + 1);
                }

                return;
            }

            if (_depths.TryGetValue(key, out var seen) && seen <= depth)
            {
                return;
            }

            _depths[key] = depth;
            var members = Members(named);
            Found[key] = new WriterModel(key, named.GetTypeDefinition(), members.Select(member => member.Model).ToArray());
            foreach (var (_, memberType) in members.Where(member => !member.Model.Redact))
            {
                Visit(memberType, depth + 1);
            }
        }

        /// <summary>A class or struct the generated code can name, with no type parameter left open.</summary>
        private bool Writable(INamedTypeSymbol type) =>
            type.TypeKind is TypeKind.Class or TypeKind.Struct &&
            !type.IsStatic &&
            !type.IsAnonymousType &&
            !type.IsTupleType &&
            Nameable(type);

        private bool Nameable(INamedTypeSymbol type) =>
            !type.IsRefLikeType &&
            !HasTypeParameter(type) &&
            compilation.IsSymbolAccessibleWithin(type, compilation.Assembly);

        /// <summary>
        /// The writer of a <c>Task&lt;T&gt;</c> or <c>ValueTask&lt;T&gt;</c>, or of a collection that the built-in writing
        /// cannot see as one because it is not a non-generic <c>ICollection</c>, such as a <c>HashSet&lt;T&gt;</c>.
        /// A dictionary is left to the built-in writing, which writes its keys. Null for any other type.
        /// </summary>
        private static WriterModel? Special(INamedTypeSymbol type, string key)
        {
            var definition = type.OriginalDefinition.ToDisplayString();
            if (definition is "System.Threading.Tasks.Task<TResult>" or "System.Threading.Tasks.ValueTask<TResult>")
            {
                return new WriterModel(key, type.GetTypeDefinition(), System.Array.Empty<WriterMemberModel>(), WriterKind.Task);
            }

            var faces = type.AllInterfaces.Prepend(type).ToArray();
            if (faces.Any(face => face.OriginalDefinition.ToDisplayString() is
                    "System.Collections.ICollection" or "System.Collections.IDictionary" or
                    "System.Collections.Generic.IDictionary<TKey, TValue>" or "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>"))
            {
                return null;
            }

            var collection =
                faces.FirstOrDefault(face => face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IReadOnlyCollection_T) ??
                faces.FirstOrDefault(face => face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_ICollection_T);
            return collection is null
                ? null
                : new WriterModel(key, type.GetTypeDefinition(), System.Array.Empty<WriterMemberModel>(), WriterKind.Items, collection.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }

        private static bool HasTypeParameter(INamedTypeSymbol type) =>
            type.TypeArguments.Any(argument => argument is ITypeParameterSymbol || (argument is INamedTypeSymbol inner && HasTypeParameter(inner))) ||
            (type.ContainingType is { } outer && HasTypeParameter(outer));

        /// <summary>
        /// The public instance fields and the public properties with a getter and no index parameter, those of
        /// the base classes in the user's code first, each in declaration order. A member that a derived class
        /// overrides or hides keeps the place of its first declaration.
        /// </summary>
        private List<(WriterMemberModel Model, ITypeSymbol Type)> Members(INamedTypeSymbol type)
        {
            var chain = new List<INamedTypeSymbol>();
            for (var current = type; current is not null && !IsFramework(current) && !IsOurs(current); current = current.BaseType)
            {
                chain.Insert(0, current);
            }

            var members = new List<(WriterMemberModel Model, ITypeSymbol Type)>();
            var names = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (var declaring in chain)
            {
                foreach (var member in declaring.GetMembers())
                {
                    if (member.IsStatic || member.DeclaredAccessibility != Accessibility.Public)
                    {
                        continue;
                    }

                    ITypeSymbol memberType;
                    bool read;
                    switch (member)
                    {
                        case IFieldSymbol { IsConst: false } field:
                            memberType = field.Type;
                            read = false;
                            break;
                        case IPropertySymbol { IsIndexer: false, GetMethod.DeclaredAccessibility: Accessibility.Public } property:
                            memberType = property.Type;
                            read = true;
                            break;
                        default:
                            continue;
                    }

                    if (memberType.IsRefLikeType || memberType is IPointerTypeSymbol or IFunctionPointerTypeSymbol || !names.Add(member.Name) || Has(member, DoNotWriteAttribute) || AssemblyRule(declaring, member.Name, DoNotWriteAttribute))
                    {
                        continue;
                    }

                    var redact = Has(member, RedactAttribute) || AssemblyRule(declaring, member.Name, RedactAttribute);
                    members.Add((new WriterMemberModel(member.Name, read, redact), memberType));
                }
            }

            return members;
        }

        private static bool Has(ISymbol member, string attribute)
        {
            for (var current = member; current is not null; current = (current as IPropertySymbol)?.OverriddenProperty)
            {
                if (current.GetAttributes().Any(data => data.AttributeClass?.ToDisplayString() == attribute))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when <c>[assembly: DoNotWrite&lt;T&gt;(name)]</c> or <c>[assembly: Redact&lt;T&gt;(name)]</c> names the member.</summary>
        private bool AssemblyRule(INamedTypeSymbol type, string member, string attribute)
        {
            if (_assemblyRules is null)
            {
                _assemblyRules = new Dictionary<(string, string), bool>();
                foreach (var data in compilation.Assembly.GetAttributes())
                {
                    if (data.AttributeClass is { IsGenericType: true } attributeClass &&
                        attributeClass.ConstructedFrom.ToDisplayString() is var name &&
                        (name == DoNotWriteAttribute + "<T>" || name == RedactAttribute + "<T>") &&
                        data.ConstructorArguments.Length == 1 &&
                        data.ConstructorArguments[0].Value is string named)
                    {
                        _assemblyRules[(attributeClass.TypeArguments[0].OriginalDefinition.ToDisplayString() + "|" + name, named)] = true;
                    }
                }
            }

            return _assemblyRules.ContainsKey((type.OriginalDefinition.ToDisplayString() + "|" + attribute + "<T>", member));
        }
    }
}
