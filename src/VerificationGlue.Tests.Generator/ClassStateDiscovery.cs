using System.Collections.Generic;
using System.Linq;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// The state of a test class that the failure record writes: the fields and auto-properties that the class and its
/// base classes declare in source, in declaration order with those of the base classes first, and the primary
/// constructor parameters the class captures. A <c>partial</c> class gets them as an explicit implementation of
/// <c>ITestClassState</c>, which reads its own members directly. A class that is not <c>partial</c> gets a static
/// method in a generated class, which reads a member it cannot reach through an <c>[UnsafeAccessor]</c> method.
/// </summary>
/// <param name="Namespace">The namespace of the class, or null for the global namespace.</param>
/// <param name="Containers">The declarations of the types the class is nested in, outermost first, such as <c>partial class Outer</c>.</param>
/// <param name="Partial">The declaration of a <c>partial</c> class, such as <c>partial class OrderTests</c>, or null.</param>
/// <param name="TypeText">The class, fully qualified.</param>
/// <param name="Helper">The name of the generated class of a class that is not <c>partial</c>.</param>
/// <param name="Members">The members in the order the record shows them.</param>
/// <param name="Accessors">The <c>[UnsafeAccessor]</c> declarations the members read through, as C#.</param>
internal sealed record ClassStateModel(
    string? Namespace,
    EquatableArray<string> Containers,
    string? Partial,
    string TypeText,
    string Helper,
    EquatableArray<StateMemberModel> Members,
    EquatableArray<string> Accessors)
{
    public const string AccessorsClass = "__VerificationGlueState";
}

/// <summary>
/// One member of the class state. <see cref="Read"/> is the C# that reads it, with <c>{0}</c> for the instance,
/// or null when generated code cannot read it.
/// </summary>
internal sealed record StateMemberModel(string Name, bool IsStatic, string? Read);

internal static class ClassStateDiscovery
{
    private const string UnsafeAccessorAttribute = "System.Runtime.CompilerServices.UnsafeAccessorAttribute";

    /// <summary>The type that .NET 9 added with the support of generic types in <c>[UnsafeAccessor]</c>.</summary>
    private const string Net9Marker = "System.Threading.Lock";

    private const string Accessor = "global::System.Runtime.CompilerServices.UnsafeAccessor(global::System.Runtime.CompilerServices.UnsafeAccessorKind.";

    /// <summary>The state of <paramref name="type"/>, or null when it has no member to write or is static.</summary>
    public static ClassStateModel? Read(INamedTypeSymbol type, Compilation compilation)
    {
        if (type.IsStatic || type.TypeKind != TypeKind.Class)
        {
            return null;
        }

        var partial = IsPartial(type);
        var reader = new Reader(type, compilation, partial);
        var chain = new List<INamedTypeSymbol>();
        for (var current = type; current is not null && current.Locations.Any(location => location.IsInSource); current = current.BaseType)
        {
            chain.Insert(0, current);
        }

        foreach (var declaring in chain)
        {
            reader.AddMembers(declaring, chain);
        }

        if (reader.Members.Count == 0)
        {
            return null;
        }

        return new ClassStateModel(
            type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
            Containers(type).ToArray(),
            partial ? "partial " + Keyword(type) + " " + Identifier(type.Name) : null,
            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            "ClassState_" + new string(MetadataName(type).Select(character => char.IsLetterOrDigit(character) ? character : '_').ToArray()),
            reader.Members.ToArray(),
            reader.Accessors.ToArray());
    }

    /// <summary>True when the class and each type it is nested in have a <c>partial</c> declaration, so generated code can add a part.</summary>
    private static bool IsPartial(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.IsFileLocal || !current.DeclaringSyntaxReferences.Any(reference =>
                    reference.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword)))
            {
                return false;
            }
        }

        return true;
    }

    private static IEnumerable<string> Containers(INamedTypeSymbol type)
    {
        var containers = new List<string>();
        for (var outer = type.ContainingType; outer is not null; outer = outer.ContainingType)
        {
            containers.Insert(0, "partial " + Keyword(outer) + " " + Identifier(outer.Name));
        }

        return containers;
    }

    private static string Keyword(INamedTypeSymbol type) => type.TypeKind switch
    {
        TypeKind.Struct => type.IsRecord ? "record struct" : "struct",
        TypeKind.Interface => "interface",
        _ => type.IsRecord ? "record" : "class",
    };

    private static string MetadataName(INamedTypeSymbol type)
    {
        var name = type.Name;
        for (var outer = type.ContainingType; outer is not null; outer = outer.ContainingType)
        {
            name = outer.Name + "_" + name;
        }

        return type.ContainingNamespace.IsGlobalNamespace ? name : type.ContainingNamespace.ToDisplayString() + "_" + name;
    }

    private static string Identifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None && SyntaxFacts.GetContextualKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

    private static string Literal(string text) => SymbolDisplay.FormatLiteral(text, quote: true);

    private sealed class Reader(INamedTypeSymbol testClass, Compilation compilation, bool partial)
    {
        private readonly bool _accessors = compilation.GetTypeByMetadataName(UnsafeAccessorAttribute) is not null;
        private readonly bool _genericAccessors = compilation.GetTypeByMetadataName(Net9Marker) is not null;
        private readonly HashSet<string> _names = new(System.StringComparer.Ordinal);
        private readonly List<StateMemberModel> _instance = [];
        private readonly List<StateMemberModel> _shared = [];

        /// <summary>The instance members, then the static ones.</summary>
        public List<StateMemberModel> Members => [.. _instance, .. _shared];

        public List<string> Accessors { get; } = [];

        /// <summary>Adds the members of <paramref name="declaring"/>, one of <paramref name="chain"/>, the classes from the furthest base in source to the test class.</summary>
        public void AddMembers(INamedTypeSymbol declaring, List<INamedTypeSymbol> chain)
        {
            var own = SymbolEqualityComparer.Default.Equals(declaring, testClass);
            var derived = chain.Skip(chain.IndexOf(declaring) + 1).ToList();
            var instance = _instance;
            var shared = _shared;
            var members = declaring.GetMembers();
            foreach (var member in members)
            {
                ITypeSymbol type;
                switch (member)
                {
                    case IFieldSymbol { IsConst: false, IsImplicitlyDeclared: false, IsFixedSizeBuffer: false } field:
                        type = field.Type;
                        break;
                    case IPropertySymbol { IsIndexer: false, IsImplicitlyDeclared: false, GetMethod: not null, ExplicitInterfaceImplementations.Length: 0 } property
                        when members.OfType<IFieldSymbol>().Any(field => SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, property)):
                        type = property.Type;
                        break;
                    default:
                        continue;
                }

                if (type.IsRefLikeType || type is IPointerTypeSymbol or IFunctionPointerTypeSymbol)
                {
                    continue;
                }

                var hidden = derived.Any(type => !type.GetMembers(member.Name).IsEmpty);
                Add(member.IsStatic ? shared : instance, new StateMemberModel(member.Name, member.IsStatic, ReadOf(member, declaring, hidden)));
            }

            foreach (var parameter in CapturedParameters(declaring))
            {
                if (!members.Any(member => member.Name == parameter))
                {
                    Add(instance, new StateMemberModel(parameter, false, own && partial ? Identifier(parameter) : null));
                }
            }
        }

        /// <summary>Adds <paramref name="model"/> unless a base class already added a member of that name, which keeps its place.</summary>
        private void Add(List<StateMemberModel> members, StateMemberModel model)
        {
            if (_names.Add((model.IsStatic ? "static " : "") + model.Name))
            {
                members.Add(model);
            }
        }

        /// <summary>
        /// The C# that reads <paramref name="member"/>, or null when generated code cannot read it. A member that a
        /// derived class hides is read through an accessor, because a cast to a base class cannot reach a protected member.
        /// </summary>
        private string? ReadOf(ISymbol member, INamedTypeSymbol declaring, bool hidden)
        {
            var owner = declaring.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var name = Identifier(member.Name);
            ISymbol within = partial ? testClass : compilation.Assembly;
            if (compilation.IsSymbolAccessibleWithin(member, within) && (member.IsStatic || !hidden))
            {
                return member.IsStatic ? owner + "." + name : "{0}." + name;
            }

            var type = member is IFieldSymbol field ? field.Type : ((IPropertySymbol)member).Type;
            if (!_accessors || !Nameable(type) || (IsGeneric(declaring) && !_genericAccessors))
            {
                return null;
            }

            var index = Accessors.Count;
            var kind = (member is IFieldSymbol ? "Field" : "Method") switch
            {
                var plain when member.IsStatic => "Static" + plain,
                var plain => plain,
            };
            var target = member is IFieldSymbol ? member.Name : "get_" + member.Name;
            var original = member is IFieldSymbol originalField ? originalField.OriginalDefinition.Type : ((IPropertySymbol)member).OriginalDefinition.Type;
            var returns = (member is IFieldSymbol ? "ref " : "") + original.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var prefix = partial ? ClassStateModel.AccessorsClass + "." : "";
            var argument = member.IsStatic ? "null!" : "{0}";
            if (!IsGeneric(declaring))
            {
                Accessors.Add(
                    "[" + Accessor + kind + ", Name = " + Literal(target) + ")]\n" +
                    "public static extern " + returns + " Read" + index + "(" + owner + " owner);");
                return prefix + "Read" + index + "(" + argument + ")";
            }

            // A generic type's accessor is declared in a class with the same type parameters, and called on the closed form.
            var parameters = TypeParameters(declaring.OriginalDefinition);
            var arguments = TypeArguments(declaring);
            Accessors.Add(
                "public static class Read" + index + "<" + string.Join(", ", parameters.Select(parameter => parameter.Name)) + ">\n{\n" +
                "    [" + Accessor + kind + ", Name = " + Literal(target) + ")]\n" +
                "    public static extern " + returns + " Read(" + declaring.OriginalDefinition.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + " owner);\n}");
            return prefix + "Read" + index + "<" + string.Join(", ", arguments.Select(argument => argument.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat))) + ">.Read(" + argument + ")";
        }

        /// <summary>True when generated code outside the class can name <paramref name="type"/>, which an accessor's signature needs.</summary>
        private bool Nameable(ITypeSymbol type) => type switch
        {
            IArrayTypeSymbol array => Nameable(array.ElementType),
            ITypeParameterSymbol => true,
            INamedTypeSymbol named => compilation.IsSymbolAccessibleWithin(named.OriginalDefinition, compilation.Assembly) &&
                named.TypeArguments.All(Nameable) && (named.ContainingType is null || Nameable(named.ContainingType)),
            _ => false,
        };

        private static bool IsGeneric(INamedTypeSymbol type)
        {
            for (var current = type; current is not null; current = current.ContainingType)
            {
                if (current.TypeArguments.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static List<ITypeParameterSymbol> TypeParameters(INamedTypeSymbol type)
        {
            var parameters = new List<ITypeParameterSymbol>();
            for (var current = type; current is not null; current = current.ContainingType)
            {
                parameters.InsertRange(0, current.TypeParameters);
            }

            return parameters;
        }

        private static List<ITypeSymbol> TypeArguments(INamedTypeSymbol type)
        {
            var arguments = new List<ITypeSymbol>();
            for (var current = type; current is not null; current = current.ContainingType)
            {
                arguments.InsertRange(0, current.TypeArguments);
            }

            return arguments;
        }

        /// <summary>
        /// The primary constructor parameters of <paramref name="type"/> that a member body names, which the compiler
        /// keeps in a field. A record's parameters are properties, so a record has none here.
        /// </summary>
        private static IEnumerable<string> CapturedParameters(INamedTypeSymbol type)
        {
            var declarations = type.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax()).OfType<TypeDeclarationSyntax>().ToList();
            var parameters = declarations.OfType<ClassDeclarationSyntax>().SelectMany(declaration => declaration.ParameterList?.Parameters ?? default)
                .Select(parameter => parameter.Identifier.ValueText)
                .ToList();
            if (parameters.Count == 0)
            {
                return [];
            }

            var named = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (var declaration in declarations)
            {
                foreach (var member in declaration.Members)
                {
                    if (member is BaseFieldDeclarationSyntax or BaseTypeDeclarationSyntax)
                    {
                        continue;
                    }

                    foreach (var identifier in member.DescendantNodes().OfType<IdentifierNameSyntax>())
                    {
                        var name = identifier.Identifier.ValueText;
                        if (!parameters.Contains(name) || !InBody(identifier, member) ||
                            identifier.Parent is MemberAccessExpressionSyntax access && access.Name == identifier ||
                            identifier.Parent is NameColonSyntax)
                        {
                            continue;
                        }

                        named.Add(name);
                    }
                }
            }

            return parameters.Where(named.Contains);
        }

        /// <summary>True when <paramref name="node"/> is in a body of <paramref name="member"/>, and not in a property initializer.</summary>
        private static bool InBody(SyntaxNode node, MemberDeclarationSyntax member)
        {
            for (var current = node.Parent; current is not null && current != member; current = current.Parent)
            {
                if (current is BlockSyntax or ArrowExpressionClauseSyntax)
                {
                    return true;
                }

                if (current is EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax })
                {
                    return false;
                }
            }

            return false;
        }
    }
}
