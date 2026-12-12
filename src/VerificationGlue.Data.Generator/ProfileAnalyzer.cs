using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Data.Generator;

/// <summary>The names of the profiles of <c>Profiles</c> in VerificationGlue.Data, which "Profiles" in docs/design/generated-data.md lists.</summary>
internal static class ProfileNames
{
    public const string GenerateProfileAttribute = "VerificationGlue.Data.GenerateProfileAttribute";

    public static readonly ImmutableArray<string> All = ["typical", "boundary", "realistic", "hostile"];

    /// <summary>The profile that <paramref name="name"/> names, ignoring case, or null when it names none.</summary>
    public static string? Find(string? name) =>
        name is null ? null : All.FirstOrDefault(profile => string.Equals(profile, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The profile of the <c>[assembly: GenerateProfile]</c> of <paramref name="compilation"/>, or null when it has none or names no profile.</summary>
    public static string? OfAssembly(Compilation compilation) =>
        compilation.Assembly.GetAttributes()
            .Where(attribute => attribute.AttributeClass?.ToDisplayString() == GenerateProfileAttribute && attribute.ConstructorArguments.Length == 1)
            .Select(attribute => Find(attribute.ConstructorArguments[0].Value as string))
            .LastOrDefault(profile => profile is not null);
}

/// <summary>
/// Reports VGD0018 at each <c>Profile</c> of <c>[Generate]</c> and each <c>[assembly: GenerateProfile]</c> whose name is
/// not one of <see cref="ProfileNames.All"/>, ignoring case.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ProfileAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.UnknownProfile];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var generate = start.Compilation.GetTypeByMetadataName(PlanGenerator.GenerateAttribute);
            var assembly = start.Compilation.GetTypeByMetadataName(ProfileNames.GenerateProfileAttribute);
            if (generate is null && assembly is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                node =>
                {
                    var attribute = (AttributeSyntax)node.Node;
                    if (attribute.ArgumentList is not { Arguments.Count: > 0 } arguments ||
                        node.SemanticModel.GetSymbolInfo(attribute, node.CancellationToken).Symbol is not IMethodSymbol { ContainingType: var type })
                    {
                        return;
                    }

                    AttributeArgumentSyntax? named;
                    if (SymbolEqualityComparer.Default.Equals(type, generate))
                    {
                        named = arguments.Arguments.FirstOrDefault(argument => argument.NameEquals?.Name.Identifier.ValueText == "Profile");
                    }
                    else if (SymbolEqualityComparer.Default.Equals(type, assembly))
                    {
                        named = arguments.Arguments.FirstOrDefault(argument => argument.NameEquals is null && argument.NameColon is null) ??
                            arguments.Arguments.FirstOrDefault(argument => argument.NameColon?.Name.Identifier.ValueText == "profile");
                    }
                    else
                    {
                        return;
                    }

                    if (named is null || node.SemanticModel.GetConstantValue(named.Expression, node.CancellationToken) is not { HasValue: true } value)
                    {
                        return;
                    }

                    var name = value.Value as string;
                    var nullAllowed = SymbolEqualityComparer.Default.Equals(type, generate);
                    if (name is null && nullAllowed || ProfileNames.Find(name) is not null)
                    {
                        return;
                    }

                    var effect = nullAllowed
                        ? "The test that takes the parameter fails with ArgumentException"
                        : "The registration of the assembly does not set it";
                    node.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnknownProfile, named.Expression.GetLocation(), name ?? "null", effect));
                },
                SyntaxKind.Attribute);
        });
    }
}
