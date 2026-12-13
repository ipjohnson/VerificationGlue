using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// Reports a method with an attribute whose class implements <c>ITestAttribute</c> when the generator does not discover
/// it, because no test attribute of the method is written with a name that ends in <c>Test</c> (VGT0024). The generator
/// reads only methods with such a name, as <see cref="TestDiscovery.HasTestName"/> decides, so the method does not run.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestAttributeNameAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.TestAttributeName];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (start.Compilation.GetTypeByMetadataName(KnownTypes.ITestAttribute) is null)
            {
                return;
            }

            start.RegisterSymbolAction(symbol =>
            {
                var method = (IMethodSymbol)symbol.Symbol;
                AttributeSyntax? unnamed = null;
                foreach (var attribute in method.GetAttributes())
                {
                    if (attribute.AttributeClass is not { } type || !TestDiscovery.ImplementsTestAttribute(type) ||
                        attribute.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken) is not AttributeSyntax syntax)
                    {
                        continue;
                    }

                    if (TestDiscovery.HasTestName(syntax) && TestDiscovery.IsTestAttribute(attribute))
                    {
                        return;
                    }

                    unnamed ??= syntax;
                }

                if (unnamed is not null)
                {
                    symbol.ReportDiagnostic(Diagnostic.Create(
                        Diagnostics.TestAttributeName, unnamed.GetLocation(), method.Name, unnamed.Name.ToString()));
                }
            }, SymbolKind.Method);
        });
    }
}
