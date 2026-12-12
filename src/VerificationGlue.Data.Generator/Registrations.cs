using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Data.Generator;

/// <summary>What the generated file of a compilation needs beyond its plans.</summary>
/// <param name="Registration">The name of the registration class of this assembly, such as <c>GeneratedDataRegistration_Shop_Tests</c>.</param>
/// <param name="References">The registration class of each reference with <c>[assembly: GeneratedData]</c>, fully qualified, in the order of the assemblies' names.</param>
/// <param name="Conflicts">The plans of each type that two references both have a plan for, when neither of them references the other.</param>
/// <param name="Datasets">The lists that providers replace.</param>
/// <param name="Profile">The profile that <c>[assembly: GenerateProfile]</c> names, in lower case, or null.</param>
internal sealed record AssemblyData(string Registration, EquatableArray<string> References, EquatableArray<PlanSet> Conflicts, EquatableArray<DatasetUse> Datasets, string? Profile = null);

/// <summary>
/// Reads the <c>[assembly: GeneratedData]</c> attributes of the references of a compilation, as "Loading across
/// assemblies" in docs/design/generated-data.md says. It reads no other types of the references.
/// </summary>
internal static class Registrations
{
    public const string GeneratedDataAttribute = "VerificationGlue.Data.GeneratedDataAttribute";
    public const string Namespace = "VerificationGlue.Data.Generated";

    public static AssemblyData Read(Compilation compilation, CancellationToken token)
    {
        var references = new List<(IAssemblySymbol Assembly, string Registration, List<ITypeSymbol> Plans)>();
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            foreach (var attribute in assembly.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() != GeneratedDataAttribute ||
                    attribute.ConstructorArguments.Length != 2 ||
                    attribute.ConstructorArguments[0].Value is not INamedTypeSymbol registration ||
                    !TypeNames.CanName(registration, compilation))
                {
                    continue;
                }

                var plans = attribute.ConstructorArguments[1].Kind == TypedConstantKind.Array
                    ? attribute.ConstructorArguments[1].Values.Select(value => value.Value).OfType<ITypeSymbol>().ToList()
                    : [];
                references.Add((assembly, TypeNames.Name(registration), plans));
            }
        }

        references.Sort((x, y) => string.CompareOrdinal(x.Assembly.Identity.Name, y.Assembly.Identity.Name));
        token.ThrowIfCancellationRequested();

        var conflicts = new List<PlanSet>();
        var reach = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var byType = references
            .SelectMany(reference => reference.Plans.Select(type => (Type: type, reference.Assembly)))
            .GroupBy(each => TypeNames.Name(each.Type), StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal);
        foreach (var group in byType)
        {
            var assemblies = group.Select(each => each.Assembly).Distinct<IAssemblySymbol>(SymbolEqualityComparer.Default).ToList();
            var nearest = assemblies.Where(assembly => !assemblies.Any(other =>
                !SymbolEqualityComparer.Default.Equals(other, assembly) && Reached(other, reach).Contains(assembly.Identity.Name))).ToList();
            var type = group.First().Type;
            if (nearest.Count > 1 && TypeNames.CanName(type, compilation) && PlanReader.Read(type, compilation) is { } set)
            {
                conflicts.Add(set);
            }
        }

        return new AssemblyData(
            ClassName(compilation.AssemblyName ?? ""),
            references.Select(reference => reference.Registration).ToEquatable(),
            conflicts.ToEquatable(),
            ProviderSet.For(compilation).Datasets,
            ProfileNames.OfAssembly(compilation));
    }

    /// <summary>The name of the registration class of an assembly: <c>GeneratedDataRegistration_</c> and the assembly's name as <see cref="Identifier"/> writes it.</summary>
    public static string ClassName(string assemblyName) => "GeneratedDataRegistration_" + Identifier(assemblyName);

    /// <summary>The text with each character that an identifier cannot hold written as <c>_</c>.</summary>
    public static string Identifier(string text)
    {
        var written = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            written.Append(SyntaxFacts.IsIdentifierPartCharacter(character) ? character : '_');
        }

        return written.ToString();
    }

    /// <summary>The names of the assemblies that <paramref name="assembly"/> references, directly or through others.</summary>
    private static HashSet<string> Reached(IAssemblySymbol assembly, Dictionary<string, HashSet<string>> reach)
    {
        if (reach.TryGetValue(assembly.Identity.Name, out var found))
        {
            return found;
        }

        found = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<IAssemblySymbol>();
        pending.Push(assembly);
        while (pending.Count > 0)
        {
            foreach (var referenced in pending.Pop().Modules.SelectMany(module => module.ReferencedAssemblySymbols))
            {
                if (found.Add(referenced.Identity.Name))
                {
                    pending.Push(referenced);
                }
            }
        }

        reach[assembly.Identity.Name] = found;
        return found;
    }
}
