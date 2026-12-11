using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Data.Generator;

/// <summary>A class with <c>[LanguagePack]</c> that the registration of its assembly puts in <c>Locales</c>.</summary>
/// <param name="Culture">The culture of the pack, such as <c>de</c>.</param>
/// <param name="TypeName">The class, fully qualified.</param>
internal sealed record LanguagePack(string Culture, string TypeName);

/// <summary>
/// Reads the <c>[LanguagePack]</c> classes of "Languages" in docs/design/generated-data.md, and why the registration
/// cannot make one, if it cannot.
/// </summary>
internal static class LanguagePacks
{
    public const string LanguagePackAttribute = "VerificationGlue.Data.LanguagePackAttribute";
    public const string EnglishDataClass = "VerificationGlue.Data.EnglishData";

    /// <summary>The pack that <paramref name="attribute"/> on <paramref name="type"/> declares, or null when <see cref="Problem"/> finds one.</summary>
    public static LanguagePack? Read(INamedTypeSymbol type, AttributeData attribute, Compilation compilation) =>
        Problem(type, attribute, compilation) is null
            ? new LanguagePack((string)attribute.ConstructorArguments[0].Value!, TypeNames.Name(type))
            : null;

    /// <summary>Why the registration of the assembly cannot make <paramref name="type"/> the pack that <paramref name="attribute"/> names, as a clause, or null when it can.</summary>
    public static string? Problem(INamedTypeSymbol type, AttributeData attribute, Compilation compilation)
    {
        if (attribute.ConstructorArguments.Length != 1 || attribute.ConstructorArguments[0].Value is not string name || string.IsNullOrWhiteSpace(name))
        {
            return "its culture is empty";
        }

        var english = compilation.GetTypeByMetadataName(EnglishDataClass);
        var derives = false;
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            derives |= SymbolEqualityComparer.Default.Equals(current, english);
        }

        if (!derives)
        {
            return "it does not derive from EnglishData";
        }

        if (type.IsAbstract)
        {
            return "it is abstract";
        }

        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.IsGenericType)
            {
                return "it is generic";
            }
        }

        if (!TypeNames.CanName(type, compilation))
        {
            return "the registration of its assembly cannot name it, because it is private, protected or file-local";
        }

        if (!type.InstanceConstructors.Any(constructor => constructor.Parameters.Length == 0 && compilation.IsSymbolAccessibleWithin(constructor, compilation.Assembly)))
        {
            return "it has no constructor without parameters that its assembly can call";
        }

        return null;
    }
}

/// <summary>Reports VGD0017 at each <c>[LanguagePack]</c> on a class that the registration of its assembly cannot make, as <see cref="LanguagePacks.Problem"/> checks it.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LanguagePackAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.PackNotRegistered];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (start.Compilation.GetTypeByMetadataName(LanguagePacks.LanguagePackAttribute) is not { } attributeClass)
            {
                return;
            }

            start.RegisterSymbolAction(
                symbol =>
                {
                    var type = (INamedTypeSymbol)symbol.Symbol;
                    foreach (var attribute in type.GetAttributes())
                    {
                        if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeClass) ||
                            LanguagePacks.Problem(type, attribute, symbol.Compilation) is not { } problem)
                        {
                            continue;
                        }

                        var location = attribute.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken).GetLocation() ?? Location.None;
                        symbol.ReportDiagnostic(Diagnostic.Create(Diagnostics.PackNotRegistered, location, type.ToDisplayString(), problem));
                    }
                },
                SymbolKind.NamedType);
        });
    }
}
