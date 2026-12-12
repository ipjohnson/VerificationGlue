using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// Reports a method that has a test attribute of xunit, NUnit, MSTest or TUnit, or of a class derived from one, and no
/// <c>[VerifyTest]</c> (VGT0023), because VerificationGlue.Tests does not run it. The diagnostic's properties hold <see cref="FrameworkProperty"/>, the name of the
/// framework, and <see cref="AttributeProperty"/>, the metadata name of the framework attribute the method's attribute
/// is or derives from, for the code fixes of VerificationGlue.Migrate. Its additional location is the attribute. A
/// compilation in which none of the framework attributes resolves registers no action.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OtherFrameworkAnalyzer : DiagnosticAnalyzer
{
    public const string FrameworkProperty = "Framework";

    public const string AttributeProperty = "Attribute";

    private static readonly (string MetadataName, string Framework)[] TestAttributes =
    [
        ("Xunit.FactAttribute", "xunit"),
        ("Xunit.TheoryAttribute", "xunit"),
        ("NUnit.Framework.TestAttribute", "NUnit"),
        ("NUnit.Framework.TestCaseAttribute", "NUnit"),
        ("NUnit.Framework.TestCaseSourceAttribute", "NUnit"),
        ("NUnit.Framework.TheoryAttribute", "NUnit"),
        ("Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute", "MSTest"),
        ("TUnit.Core.TestAttribute", "TUnit"),
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.OtherFrameworkTest];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var known = new Dictionary<INamedTypeSymbol, ImmutableDictionary<string, string?>>(SymbolEqualityComparer.Default);
            foreach (var (metadataName, framework) in TestAttributes)
            {
                if (start.Compilation.GetTypeByMetadataName(metadataName) is { } type)
                {
                    known[type] = ImmutableDictionary<string, string?>.Empty
                        .Add(FrameworkProperty, framework)
                        .Add(AttributeProperty, metadataName);
                }
            }

            if (known.Count == 0 || start.Compilation.GetTypeByMetadataName(KnownTypes.VerifyTestAttribute) is not { } verifyTest)
            {
                return;
            }

            start.RegisterSymbolAction(symbol =>
            {
                var method = (IMethodSymbol)symbol.Symbol;
                var attributes = method.GetAttributes();
                if (attributes.Any(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, verifyTest)))
                {
                    return;
                }

                foreach (var attribute in attributes)
                {
                    if (Match(attribute.AttributeClass, known) is not { } properties)
                    {
                        continue;
                    }

                    var name = attribute.AttributeClass!.Name;
                    if (name.EndsWith("Attribute", System.StringComparison.Ordinal) && name.Length > "Attribute".Length)
                    {
                        name = name.Substring(0, name.Length - "Attribute".Length);
                    }

                    var attributeLocation = attribute.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken).GetLocation();
                    symbol.ReportDiagnostic(Diagnostic.Create(
                        Diagnostics.OtherFrameworkTest,
                        method.Locations.FirstOrDefault() ?? Location.None,
                        attributeLocation is null ? [] : [attributeLocation],
                        properties,
                        method.Name,
                        properties[FrameworkProperty],
                        name));
                    return;
                }
            }, SymbolKind.Method);
        });
    }

    /// <summary>The properties of the nearest framework attribute that <paramref name="type"/> is or derives from, or null.</summary>
    private static ImmutableDictionary<string, string?>? Match(INamedTypeSymbol? type, Dictionary<INamedTypeSymbol, ImmutableDictionary<string, string?>> known)
    {
        for (; type is not null; type = type.BaseType)
        {
            if (known.TryGetValue(type.OriginalDefinition, out var properties))
            {
                return properties;
            }
        }

        return null;
    }
}
