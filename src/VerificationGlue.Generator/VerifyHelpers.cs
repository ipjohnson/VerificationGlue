using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Generator;

/// <summary>How generated code reaches the method of a <c>[VerifyHelper]</c> call.</summary>
internal enum HelperAccess
{
    /// <summary>The method is internal or public, so the interceptor calls it.</summary>
    Direct,

    /// <summary>The method is private or protected, so the interceptor calls it through an <c>[UnsafeAccessor]</c>.</summary>
    Accessor,
}

/// <summary>
/// The rules for calls of <c>[VerifyHelper]</c> methods. The generator intercepts a call to add its
/// line to failures, and the analyzer reports a call it cannot intercept with VG0012.
/// </summary>
internal static class VerifyHelpers
{
    public const string AttributeMetadataName = "VerificationGlue.VerifyHelperAttribute";

    private const string LibraryName = "VerificationGlue";

    private static readonly ConditionalWeakTable<IAssemblySymbol, string[]> s_referencedNames = new();

    /// <summary>
    /// The names of the <c>[VerifyHelper]</c> methods of the assemblies that <paramref name="compilation"/> references.
    /// Only <c>VerificationGlue</c> and an assembly that references it can declare one.
    /// </summary>
    public static EquatableArray<string> ReferencedNames(Compilation compilation) =>
        new(compilation.SourceModule.ReferencedAssemblySymbols
            .Where(MayDeclareHelpers)
            .SelectMany(assembly => s_referencedNames.GetValue(assembly, DeclaredNames))
            .Distinct()
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray());

    /// <summary>The calls in <paramref name="tree"/> written with one of <paramref name="names"/>, in source order.</summary>
    public static IEnumerable<InvocationExpressionSyntax> Candidates(SyntaxTree tree, ISet<string> names, CancellationToken token)
    {
        foreach (var node in tree.GetRoot(token).DescendantNodes())
        {
            if (node is InvocationExpressionSyntax invocation && CalledName(invocation) is { } name && names.Contains(name))
            {
                yield return invocation;
            }
        }
    }

    /// <summary>The name that <paramref name="invocation"/> calls, such as <c>Check</c> in <c>x?.Check&lt;T&gt;()</c>, or null for a call of an expression.</summary>
    public static string? CalledName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        SimpleNameSyntax name => name.Identifier.ValueText,
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        _ => null,
    };

    private static bool MayDeclareHelpers(IAssemblySymbol assembly) =>
        assembly.Name == LibraryName ||
        assembly.Modules.Any(module => module.ReferencedAssemblies.Any(identity => identity.Name == LibraryName));

    private static string[] DeclaredNames(IAssemblySymbol assembly)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var containers = new Stack<INamespaceOrTypeSymbol>();
        containers.Push(assembly.GlobalNamespace);
        while (containers.Count > 0)
        {
            foreach (var member in containers.Pop().GetMembers())
            {
                switch (member)
                {
                    case INamespaceOrTypeSymbol container:
                        containers.Push(container);
                        break;
                    case IMethodSymbol { MethodKind: MethodKind.Ordinary } method when IsHelper(method):
                        names.Add(method.Name);
                        break;
                }
            }
        }

        return names.ToArray();
    }

    /// <summary>Whether <paramref name="method"/> has <c>[VerifyHelper]</c>.</summary>
    public static bool IsHelper(IMethodSymbol method) =>
        (method.ReducedFrom ?? method).OriginalDefinition.GetAttributes().Any(attribute => attribute.AttributeClass is
        {
            Name: "VerifyHelperAttribute",
            ContainingType: null,
            ContainingNamespace: { Name: "VerificationGlue", ContainingNamespace.IsGlobalNamespace: true },
        });

    /// <summary>The method a call binds to, with an extension method in its static form.</summary>
    public static IMethodSymbol Unreduced(IMethodSymbol method) => method.ReducedFrom is not null ? method.GetConstructedReducedFrom() ?? method : method;

    /// <summary>
    /// Why an interceptor cannot add the line of <paramref name="invocation"/>, which calls the
    /// helper <paramref name="target"/>, or null when it can. The reason completes the sentence
    /// "... because".
    /// </summary>
    public static string? WhyNotIntercepted(IMethodSymbol target, InvocationExpressionSyntax invocation, Compilation compilation, out HelperAccess access)
    {
        access = HelperAccess.Direct;
        var method = Unreduced(target);
        if (method.MethodKind == MethodKind.LocalFunction)
        {
            return "it is a local function";
        }

        if (method.MethodKind != MethodKind.Ordinary)
        {
            return "it is not an ordinary method";
        }

        if (invocation.Expression is MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax })
        {
            return "it is called through base";
        }

        if (!method.IsStatic && method.ContainingType.IsValueType)
        {
            return "it is an instance method of a struct";
        }

        if (method.ReturnsByRef || method.ReturnsByRefReadonly)
        {
            return "it returns by reference";
        }

        if (method.ReturnType.IsRefLikeType)
        {
            return $"it returns the ref struct '{method.ReturnType.ToDisplayString()}'";
        }

        var types = new List<ITypeSymbol> { method.ContainingType };
        if (!method.ReturnsVoid)
        {
            types.Add(method.ReturnType);
        }

        types.AddRange(method.Parameters.Select(parameter => parameter.Type));
        types.AddRange(method.TypeArguments);
        foreach (var type in types)
        {
            if (Unnameable(type, compilation) is { } part)
            {
                return $"generated code cannot name the type '{part.ToDisplayString()}'";
            }
        }

        if (compilation.IsSymbolAccessibleWithin(method, compilation.Assembly))
        {
            return null;
        }

        if (method.IsGenericMethod || IsInGenericType(method))
        {
            return "it is private or protected and generic. Make it internal";
        }

        if (method.IsVirtual || method.IsAbstract || method.IsOverride)
        {
            return "it is protected and virtual. Make it internal";
        }

        if (method.ContainingType.IsStatic)
        {
            return "it is private or protected in a static class. Make it internal";
        }

        access = HelperAccess.Accessor;
        return null;
    }

    private static bool IsInGenericType(IMethodSymbol method)
    {
        for (var type = method.ContainingType; type is not null; type = type.ContainingType)
        {
            if (type.IsGenericType)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The part of <paramref name="type"/> that code outside every type cannot name, or null.</summary>
    private static ITypeSymbol? Unnameable(ITypeSymbol type, Compilation compilation)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                return Unnameable(array.ElementType, compilation);
            case ITypeParameterSymbol or IPointerTypeSymbol or IFunctionPointerTypeSymbol or IErrorTypeSymbol:
                return type;
            case INamedTypeSymbol named:
                if (named.IsAnonymousType || named.IsFileLocal || !compilation.IsSymbolAccessibleWithin(named.OriginalDefinition, compilation.Assembly))
                {
                    return type;
                }

                for (var containing = named.ContainingType; containing is not null; containing = containing.ContainingType)
                {
                    if (containing.TypeArguments.FirstOrDefault(argument => Unnameable(argument, compilation) is not null) is { } inner)
                    {
                        return Unnameable(inner, compilation);
                    }
                }

                return named.TypeArguments.Select(argument => Unnameable(argument, compilation)).FirstOrDefault(part => part is not null);
            default:
                return null;
        }
    }
}
