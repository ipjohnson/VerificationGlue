using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Reports the diagnostics of <see cref="PlanChecks"/> at each <c>Generate.A&lt;T&gt;()</c>, <c>Many&lt;T&gt;</c>,
/// <c>Populate&lt;T&gt;</c>, <c>EachInvalid&lt;T&gt;</c> or <c>Pairwise&lt;T&gt;</c> call, each <c>[assembly: GenerateType(typeof(T))]</c>, each
/// <c>[InvalidData]</c> of a test and each <c>[Generate]</c> parameter of a method or constructor. A call whose type is or holds a type parameter names no type, so it gets none. A
/// <c>[Generate(As = "...")]</c> whose pattern does not fill its parameter is VGD0012.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PlanAnalyzer : DiagnosticAnalyzer
{
    private const string GenerateClass = "VerificationGlue.Data.Generate";
    private const string GenerateTypeAttribute = "VerificationGlue.Data.GenerateTypeAttribute";
    private const string GeneratePlanClass = "VerificationGlue.Data.GeneratePlan`1";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [Diagnostics.NoConstructor, Diagnostics.NotCovered, Diagnostics.NotCoveredNeeded, Diagnostics.OpenCycle, Diagnostics.PatternNotDrawn, Diagnostics.ProvidersTie, Diagnostics.GenerateAsNotUsed];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var compilation = start.Compilation;
            if (compilation.GetTypeByMetadataName(GenerateClass) is not { } generate)
            {
                return;
            }

            var attribute = compilation.GetTypeByMetadataName(GenerateTypeAttribute);
            var plan = compilation.GetTypeByMetadataName(GeneratePlanClass);
            var handPlanned = new Lazy<HashSet<string>>(() => HandPlanned(compilation, plan), LazyThreadSafetyMode.ExecutionAndPublication);
            var checks = new ConcurrentDictionary<ITypeSymbol, ImmutableArray<PlanCheck>>(SymbolEqualityComparer.Default);

            void Report(ITypeSymbol type, Location location, Action<Diagnostic> report)
            {
                if (!Named(type))
                {
                    return;
                }

                foreach (var check in checks.GetOrAdd(type, key => PlanChecks.Check(key, compilation, handPlanned.Value)))
                {
                    report(Diagnostic.Create(check.Descriptor, location, check.Arguments));
                }
            }

            start.RegisterOperationAction(operation =>
            {
                if (operation.Operation is IInvocationOperation { TargetMethod: { Name: "A" or "Many" or "Populate" or "EachInvalid" or "Pairwise", TypeArguments.Length: 1 } method } invocation &&
                    SymbolEqualityComparer.Default.Equals(method.ContainingType, generate))
                {
                    Report(method.TypeArguments[0], invocation.Syntax.GetLocation(), operation.ReportDiagnostic);
                }
            }, OperationKind.Invocation);

            if (compilation.GetTypeByMetadataName(PlanGenerator.InvalidDataAttribute) is { } invalidData)
            {
                start.RegisterSymbolAction(symbol =>
                {
                    var method = (IMethodSymbol)symbol.Symbol;
                    if (method.GetAttributes().FirstOrDefault(each => SymbolEqualityComparer.Default.Equals(each.AttributeClass, invalidData)) is { } used &&
                        PlanGenerator.InvalidDataType(method) is { } type &&
                        (used.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken).GetLocation() ?? method.Locations.FirstOrDefault()) is { } location)
                    {
                        Report(type, location, symbol.ReportDiagnostic);
                    }
                }, SymbolKind.Method);
            }

            if (compilation.GetTypeByMetadataName(PlanGenerator.GenerateAttribute) is { } generateAttribute)
            {
                start.RegisterSymbolAction(symbol =>
                {
                    foreach (var parameter in ((IMethodSymbol)symbol.Symbol).Parameters)
                    {
                        if (parameter.GetAttributes().FirstOrDefault(each => SymbolEqualityComparer.Default.Equals(each.AttributeClass, generateAttribute)) is not { } generated ||
                            parameter.Locations.FirstOrDefault() is not { } location)
                        {
                            continue;
                        }

                        Report(parameter.Type, location, symbol.ReportDiagnostic);
                        if (PlanGenerator.As(generated) is { } named && !string.IsNullOrWhiteSpace(named) &&
                            PlanReader.ReadParameter(parameter, PlanReader.ParameterKey(parameter), named, compilation) is { } set && set.Parameters[0].AsMissed is not null)
                        {
                            symbol.ReportDiagnostic(Diagnostic.Create(
                                Diagnostics.GenerateAsNotUsed,
                                generated.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken).GetLocation() ?? location,
                                named,
                                parameter.Name,
                                PlanReader.PatternName(named),
                                parameter.Type.ToDisplayString()));
                        }
                    }
                }, SymbolKind.Method);
            }

            if (attribute is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(node =>
            {
                var syntax = (AttributeSyntax)node.Node;
                if (syntax.Parent is AttributeListSyntax list && list.Target?.Identifier.IsKind(SyntaxKind.AssemblyKeyword) == true &&
                    syntax.ArgumentList?.Arguments is { Count: 1 } arguments &&
                    arguments[0] is { NameEquals: null, NameColon: null, Expression: TypeOfExpressionSyntax typeOf } &&
                    node.SemanticModel.GetSymbolInfo(syntax, node.CancellationToken).Symbol is IMethodSymbol constructor &&
                    SymbolEqualityComparer.Default.Equals(constructor.ContainingType, attribute) &&
                    node.SemanticModel.GetTypeInfo(typeOf.Type, node.CancellationToken).Type is { } type)
                {
                    Report(type, syntax.GetLocation(), node.ReportDiagnostic);
                }
            }, SyntaxKind.Attribute);
        });
    }

    /// <summary>False for a type parameter, an error type, or a type that holds one.</summary>
    internal static bool Named(ITypeSymbol type) => type switch
    {
        ITypeParameterSymbol or IErrorTypeSymbol => false,
        IArrayTypeSymbol array => Named(array.ElementType),
        INamedTypeSymbol named => named.TypeArguments.All(Named) && (named.ContainingType is null || Named(named.ContainingType)),
        _ => true,
    };

    /// <summary>
    /// The keys of the types with a <c>GeneratePlan&lt;T&gt;</c> class in the compilation, as <see cref="PlanGenerator"/>
    /// finds them. The plans that the generator wrote are not counted.
    /// </summary>
    internal static HashSet<string> HandPlanned(Compilation compilation, INamedTypeSymbol? plan)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        if (plan is null)
        {
            return keys;
        }

        var pending = new Stack<INamespaceOrTypeSymbol>();
        pending.Push(compilation.Assembly.GlobalNamespace);
        while (pending.Count > 0)
        {
            foreach (var member in pending.Pop().GetMembers())
            {
                if (member is INamespaceSymbol ns)
                {
                    pending.Push(ns);
                    continue;
                }

                if (member is not INamedTypeSymbol type)
                {
                    continue;
                }

                pending.Push(type);
                if (type is { TypeKind: TypeKind.Class, IsRecord: false } &&
                    type.DeclaringSyntaxReferences.Any(reference => !reference.SyntaxTree.FilePath.EndsWith(PlanEmitter.HintName, StringComparison.Ordinal)))
                {
                    for (var current = type.BaseType; current is not null; current = current.BaseType)
                    {
                        if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, plan))
                        {
                            keys.Add(TypeNames.Name(current.TypeArguments[0]));
                            break;
                        }
                    }
                }
            }
        }

        return keys;
    }
}
