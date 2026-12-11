using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Reports the provider diagnostics of "Providers in code" in docs/design/generated-data.md at each <c>[GenerateFor]</c>
/// of the compilation.
/// <list type="bullet">
/// <item>VGD0010 at a provider that the plans cannot use, as <see cref="ProviderReader"/> checks it, and at a provider of a type that <c>[assembly: GenerateProviders]</c> shares when another assembly cannot call it.</item>
/// <item>VGD0011 at a list that replaces a built-in list for a culture that another provider replaces it for too. <see cref="PlanAnalyzer"/> reports two providers that match a member at the same rank.</item>
/// </list>
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ProviderAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.ProviderNotUsed, Diagnostics.ProvidersTie];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var compilation = start.Compilation;
            if (compilation.GetTypeByMetadataName(ProviderReader.GenerateForAttribute) is null)
            {
                return;
            }

            var shared = new HashSet<INamedTypeSymbol>(
                compilation.Assembly.GetAttributes()
                    .Where(attribute => attribute.AttributeClass?.ToDisplayString() == ProviderReader.GenerateProvidersAttribute)
                    .SelectMany(attribute => attribute.ConstructorArguments.SelectMany(argument => argument.Kind == TypedConstantKind.Array ? argument.Values : [argument]))
                    .Select(argument => argument.Value as INamedTypeSymbol)
                    .OfType<INamedTypeSymbol>(),
                SymbolEqualityComparer.Default);

            start.RegisterSymbolAction(symbol =>
            {
                var member = symbol.Symbol;
                if (member is IMethodSymbol { MethodKind: not MethodKind.Ordinary })
                {
                    return;
                }

                foreach (var found in ProviderReader.Read(member, compilation))
                {
                    var location = found.Attribute.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken).GetLocation() ?? Location.None;
                    var problem = found.Problem ??
                        (shared.Contains(member.ContainingType) && !Public(member)
                            ? "[assembly: GenerateProviders] shares it, and a project that references this assembly can call only a public member of a public type"
                            : null);
                    if (problem is not null)
                    {
                        symbol.ReportDiagnostic(Diagnostic.Create(Diagnostics.ProviderNotUsed, location, found.Name, member.ToDisplayString(), problem));
                        continue;
                    }

                    if (found.Dataset is { } use)
                    {
                        var same = ProviderSet.For(compilation).Datasets
                            .Where(each => each.Property == use.Property && string.Equals(each.Culture, use.Culture, StringComparison.OrdinalIgnoreCase))
                            .ToList();
                        if (same.Select(each => each.Expression).Distinct().Count() > 1)
                        {
                            symbol.ReportDiagnostic(Diagnostic.Create(
                                Diagnostics.ProvidersTie,
                                location,
                                Ties.And(same.Select(each => $"{each.Display} with {each.Attribute}").ToList()),
                                $"the built-in list EnglishData.{use.Property} for {(use.Culture is null ? "every culture" : use.Culture)}"));
                        }
                    }
                }
            }, SymbolKind.Method, SymbolKind.Field, SymbolKind.Property);
        });
    }

    /// <summary>True when another assembly can call <paramref name="member"/>: it, its getter and each type that holds it are public.</summary>
    private static bool Public(ISymbol member)
    {
        if (member.DeclaredAccessibility != Accessibility.Public ||
            member is IPropertySymbol { GetMethod.DeclaredAccessibility: not Accessibility.Public })
        {
            return false;
        }

        for (var type = member.ContainingType; type is not null; type = type.ContainingType)
        {
            if (type.DeclaredAccessibility != Accessibility.Public)
            {
                return false;
            }
        }

        return true;
    }
}
