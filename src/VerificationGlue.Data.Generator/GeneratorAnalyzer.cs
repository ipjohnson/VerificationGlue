using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Reports the generator diagnostics of "Generators" in docs/design/generated-data.md.
/// <list type="bullet">
/// <item>VGD0008 at each generator attribute on a property, a field, a parameter or a type that the plan does not call, as <see cref="Generators"/> checks it: its generator does not implement <c>IGenerator&lt;T&gt;</c> for the type it is on, the generated file cannot name or make it, or another generator attribute of the same target fills it first.</item>
/// <item>VGD0009 at each <c>new Random</c> and <c>Random.Shared</c> inside a type that implements <c>IGenerator&lt;T&gt;</c>, or a type nested in one.</item>
/// </list>
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GeneratorAnalyzer : DiagnosticAnalyzer
{
    private const string GeneratorInterface = "VerificationGlue.Data.IGenerator`1";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.GeneratorNotUsed, Diagnostics.RandomInGenerator];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var compilation = start.Compilation;
            if (compilation.GetTypeByMetadataName(GeneratorInterface) is not { } generator)
            {
                return;
            }

            start.RegisterSymbolAction(symbol => Attributes(symbol, compilation), SymbolKind.NamedType, SymbolKind.Property, SymbolKind.Field, SymbolKind.Method);

            if (compilation.GetTypeByMetadataName("System.Random") is not { } random)
            {
                return;
            }

            start.RegisterOperationAction(operation =>
            {
                var drawsFromRandom = operation.Operation switch
                {
                    IObjectCreationOperation creation => SymbolEqualityComparer.Default.Equals(creation.Type, random),
                    IPropertyReferenceOperation reference => reference.Property is { IsStatic: true, Name: "Shared" } &&
                        SymbolEqualityComparer.Default.Equals(reference.Property.ContainingType, random),
                    _ => false,
                };

                if (drawsFromRandom && Generator(operation.ContainingSymbol, generator) is { } type)
                {
                    operation.ReportDiagnostic(Diagnostic.Create(
                        Diagnostics.RandomInGenerator,
                        operation.Operation.Syntax.GetLocation(),
                        operation.Operation.Syntax.ToString(),
                        type.ToDisplayString()));
                }
            }, OperationKind.ObjectCreation, OperationKind.PropertyReference);
        });
    }

    private static void Attributes(SymbolAnalysisContext context, Compilation compilation)
    {
        switch (context.Symbol)
        {
            case INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } type:
                Report(context, type.GetAttributes(), type, $"the type '{type.ToDisplayString()}'", compilation);
                break;
            case IPropertySymbol { IsImplicitlyDeclared: false } property:
                Report(context, property.GetAttributes(), property.Type, $"the member '{property.ToDisplayString()}'", compilation);
                break;
            case IFieldSymbol { IsImplicitlyDeclared: false } field:
                Report(context, field.GetAttributes(), field.Type, $"the member '{field.ToDisplayString()}'", compilation);
                break;
            case IMethodSymbol method:
                var owner = method.MethodKind == MethodKind.Constructor ? method.ContainingType.ToDisplayString() : method.ToDisplayString();
                foreach (var parameter in method.Parameters)
                {
                    Report(context, parameter.GetAttributes(), parameter.Type, $"the parameter '{parameter.Name}' of '{owner}'", compilation);
                }

                break;
        }
    }

    private static void Report(SymbolAnalysisContext context, ImmutableArray<AttributeData> attributes, ITypeSymbol target, string subject, Compilation compilation)
    {
        if (attributes.IsEmpty)
        {
            return;
        }

        foreach (var found in Generators.Read(attributes, target, compilation).Where(found => found.Problem is not null))
        {
            var location = found.Attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? Location.None;
            context.ReportDiagnostic(Diagnostic.Create(Diagnostics.GeneratorNotUsed, location, found.Name, subject, found.Problem));
        }
    }

    /// <summary>The type that holds <paramref name="symbol"/>, or one it is nested in, that implements <c>IGenerator&lt;T&gt;</c>, or null.</summary>
    private static INamedTypeSymbol? Generator(ISymbol symbol, INamedTypeSymbol generator)
    {
        for (var type = symbol as INamedTypeSymbol ?? symbol.ContainingType; type is not null; type = type.ContainingType)
        {
            if (type.AllInterfaces.Any(each => SymbolEqualityComparer.Default.Equals(each.OriginalDefinition, generator)))
            {
                return type;
            }
        }

        return null;
    }
}
