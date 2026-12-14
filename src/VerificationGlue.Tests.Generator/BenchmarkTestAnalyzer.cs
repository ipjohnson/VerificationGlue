using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// Reports a <c>[BenchmarkTest&lt;T&gt;]</c> of VerificationGlue.Tests.Benchmarks that names a method that does not
/// run (VGT0025): a <c>BenchmarkResult</c> parameter whose name matches no <c>[Benchmark]</c> method of <c>T</c>,
/// ignoring case, or matches one that the attribute's filter leaves out, and a filter string that is no
/// <c>[Benchmark]</c> method of <c>T</c>. The rules are those of <c>BenchmarkSession</c> in the package, which fails
/// the test for the same names at run time. The generator references neither the package nor BenchmarkDotNet, so it
/// matches both by their metadata names.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BenchmarkTestAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.UnknownBenchmarkMethod];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (start.Compilation.GetTypeByMetadataName(KnownTypes.BenchmarkTestAttribute) is not { } benchmarkTest)
            {
                return;
            }

            var result = start.Compilation.GetTypeByMetadataName(KnownTypes.BenchmarkResult);
            start.RegisterSymbolAction(symbol =>
            {
                var method = (IMethodSymbol)symbol.Symbol;
                foreach (var attribute in method.GetAttributes())
                {
                    if (attribute.AttributeClass is { IsGenericType: true } attributeClass &&
                        SymbolEqualityComparer.Default.Equals(attributeClass.OriginalDefinition, benchmarkTest) &&
                        attributeClass.TypeArguments[0] is INamedTypeSymbol { TypeKind: not TypeKind.Error } type)
                    {
                        Analyze(method, attribute, type, result, symbol);
                    }
                }
            }, SymbolKind.Method);
        });
    }

    private static void Analyze(IMethodSymbol method, AttributeData attribute, INamedTypeSymbol type, INamedTypeSymbol? result, SymbolAnalysisContext symbol)
    {
        var all = BenchmarkMethods(type);
        var methods = all.Count == 0
            ? $"{type.Name} has no [Benchmark] method."
            : $"The [Benchmark] methods of {type.Name} are {string.Join(", ", all)}.";
        var filter = Filter(attribute);
        var syntax = attribute.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken) as AttributeSyntax;
        for (var i = 0; i < filter.Count; i++)
        {
            if (filter[i] is { } name && !all.Contains(name))
            {
                symbol.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.UnknownBenchmarkMethod, FilterLocation(syntax, i, filter.Count),
                    $"[BenchmarkTest<{type.Name}>] on '{method.Name}' names {name}, which is not a [Benchmark] method of {type.Name}. {methods}"));
            }
        }

        if (result is null)
        {
            return;
        }

        var selected = filter.Count == 0 ? all : all.Where(name => filter.Contains(name)).ToList();
        foreach (var parameter in method.Parameters)
        {
            if (!SymbolEqualityComparer.Default.Equals(parameter.Type, result) ||
                selected.Any(name => string.Equals(name, parameter.Name, System.StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var outside = all.FirstOrDefault(name => string.Equals(name, parameter.Name, System.StringComparison.OrdinalIgnoreCase));
            var message = outside is not null
                ? $"The parameter {parameter.Name} of '{method.Name}' names {type.Name}.{outside}, but the filter of [BenchmarkTest<{type.Name}>] leaves it out, " +
                  $"so the run holds {string.Join(", ", selected)}. {methods} Add {outside} to the filter or remove the parameter."
                : $"The parameter {parameter.Name} of '{method.Name}' names no [Benchmark] method of {type.Name}. " +
                  $"A BenchmarkResult parameter binds to the method of its name, ignoring case. {methods}";
            symbol.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.UnknownBenchmarkMethod, parameter.Locations.FirstOrDefault() ?? Location.None, message));
        }
    }

    /// <summary>
    /// The names of the <c>[Benchmark]</c> methods of <paramref name="type"/>, as reflection's <c>GetMethods</c> with
    /// public, non-public, instance and static methods gives them: every method <paramref name="type"/> declares, then
    /// the instance methods of its base classes that are not private. A method counts when it or a method it overrides
    /// has <c>[Benchmark]</c>.
    /// </summary>
    private static List<string> BenchmarkMethods(INamedTypeSymbol type)
    {
        var names = new List<string>();
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IMethodSymbol { MethodKind: MethodKind.Ordinary } method &&
                    (SymbolEqualityComparer.Default.Equals(current, type) || (!method.IsStatic && method.DeclaredAccessibility != Accessibility.Private)) &&
                    !names.Contains(method.Name) &&
                    IsBenchmark(method))
                {
                    names.Add(method.Name);
                }
            }
        }

        return names;
    }

    private static bool IsBenchmark(IMethodSymbol method)
    {
        for (var current = method; current is not null; current = current.OverriddenMethod)
        {
            foreach (var attribute in current.GetAttributes())
            {
                for (var attributeClass = attribute.AttributeClass; attributeClass is not null; attributeClass = attributeClass.BaseType)
                {
                    if (attributeClass.Name == "BenchmarkAttribute" && attributeClass.ToDisplayString() == KnownTypes.BenchmarkAttribute)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>The strings of the attribute's <c>params string[]</c> constructor argument, in order.</summary>
    private static List<string?> Filter(AttributeData attribute) =>
        attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0] is { Kind: TypedConstantKind.Array, IsNull: false } methods
            ? methods.Values.Select(value => value.Value as string).ToList()
            : [];

    /// <summary>The location of the filter string at <paramref name="index"/>, or of the attribute when the strings are not written one by one.</summary>
    private static Location FilterLocation(AttributeSyntax? syntax, int index, int count)
    {
        if (syntax is null)
        {
            return Location.None;
        }

        var arguments = syntax.ArgumentList?.Arguments.Where(argument => argument.NameEquals is null && argument.NameColon is null).ToList() ?? [];
        return arguments.Count == count ? arguments[index].GetLocation() : syntax.GetLocation();
    }
}
