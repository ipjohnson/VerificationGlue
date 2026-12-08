using CSharpAuthor;
using CSharpAuthor.Collections;
using VerificationGlue.Generators.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using MockSweep;

namespace VerificationGlue.Mocks.Generator.Specs;

#pragma warning disable VGT0021 // Snapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// Snapshots of the generated mocks for <c>IPriceList</c> and the class <c>TaxTable</c> in
/// <c>samples/Billing</c>, and of the <c>Arg</c> interceptors of a test file that uses them.
/// <c>docs/guide/generated/mocks.md</c> shows the mock and registry snapshots.
/// </summary>
public class GeneratedCodeSpecs
{
    private const string PriceTests = """
        using VerificationGlue.Mocks;

        static class PriceTests
        {
            static void Run(Billing.IReceipts receipts)
            {
                var prices = Mock.Of<Billing.IPriceList>();
                prices.PriceOf(Arg.Any<string>()).Returns(3);
                prices.PriceOf(Arg.Is<string>(sku => sku.Length > 0)).Returns(4);
                prices.PriceOf(Arg.Is("a")).Returns(5);
                prices.PriceOfAsync(Arg.Do<string>(sku => { }));
                receipts.Send("customer", Arg.Any<int>());
                receipts.Send(Arg.Any<string>(), Arg.Any<int>());
            }
        }
        """;

    private static readonly Lazy<GeneratorDriverRunResult> Result = new(Generate);

    [VerifyTest]
    public void Mock_for_the_billing_sample() =>
        Snapshot.Match(typeof(GeneratedCodeSpecs), nameof(Mock_for_the_billing_sample), Source("Billing_IPriceList_Mock.g.cs"));

    [VerifyTest]
    public void Class_mock_for_the_billing_sample() =>
        Snapshot.Match(typeof(GeneratedCodeSpecs), nameof(Class_mock_for_the_billing_sample), Source("Billing_TaxTable_Mock.g.cs"));

    [VerifyTest]
    public void Registry_for_the_billing_sample() =>
        Snapshot.Match(typeof(GeneratedCodeSpecs), nameof(Registry_for_the_billing_sample), Source(RegistryEmitter.HintName));

    [VerifyTest]
    public void Registry_with_every_kind_of_entry()
    {
        var store = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "Shop", "IStore");
        var log = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "Shop", "ILog");
        var repository = new GenericTypeDefinition(TypeDefinitionEnum.InterfaceDefinition, "Shop", "IRepository", [TypeDefinition.Get(typeof(int))]);
        var legacy = new AliasedTypeDefinition("Legacy", TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "Shop", "IStore"));
        string[] noAliases = [];
        var text = RegistryEmitter.Emit(new EquatableArray<RegistryEntry>(
        [
            new(store, "Shop_IStore_Mock", noAliases),
            new(TypeDefinition.Get("Shop", "Catalog"), "Shop_Catalog_Mock", noAliases, IsClass: true),
            new(TypeDefinition.Get("Shop", "Pricer"), "Shop_Pricer_Mock", noAliases, IsDelegate: true),
            new(store, "Shop_IStore_And_Shop_ILog_And_Shop_IRepository_1_System_Int32_Mock", noAliases, OtherTypes: new EquatableArray<ITypeDefinition>([log, repository])),
            new(TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, "Shop", "IOld"), "Shop_IOld_Mock", noAliases, IsObsolete: true),
            new(TypeDefinition.Get("Shop", "OldCatalog"), "Shop_OldCatalog_Mock", noAliases, IsObsolete: true, IsClass: true),
            new(legacy, "Legacy_Shop_IStore_Mock", new[] { "Legacy" }),
            new(log, "Shop_ILog_Mock", new[] { "Beta", "Alpha", "Legacy" }),
        ]));

        Snapshot.Match(typeof(GeneratedCodeSpecs), nameof(Registry_with_every_kind_of_entry), text);
    }

    [VerifyTest]
    public void Arg_interceptors_for_a_billing_test() =>
        Snapshot.Match(typeof(GeneratedCodeSpecs), nameof(Arg_interceptors_for_a_billing_test), Source(ArgInterceptorEmitter.HintName("PriceTests.cs")));

    private static string Source(string hintName) =>
        Result.Value.Results.Single().GeneratedSources.Single(source => source.HintName == hintName).SourceText.ToString();

    private static GeneratorDriverRunResult Generate()
    {
        var parseOptions = MockCompiler.ParseOptions.WithFeatures([new("InterceptorsNamespaces", "VerificationGlue.Mocks.Generated")]);
        var billing = Path.Combine(RepositoryRoot(), "samples", "Billing", "Billing.cs");
        var compilation = CSharpCompilation.Create(
            "Billing",
            [
                CSharpSyntaxTree.ParseText(File.ReadAllText(billing), parseOptions, "Billing.cs"),
                CSharpSyntaxTree.ParseText("global using System; global using System.Linq; global using System.Threading.Tasks;", parseOptions, "ImplicitUsings.cs"),
                CSharpSyntaxTree.ParseText(
                    """
                    static class Uses
                    {
                        static object Price() => VerificationGlue.Mocks.Mock.Of<Billing.IPriceList>();
                        static object Tax() => VerificationGlue.Mocks.Mock.Of<Billing.TaxTable>(0.2m);
                    }
                    """,
                    parseOptions,
                    "Uses.cs"),
                CSharpSyntaxTree.ParseText(PriceTests, parseOptions, "PriceTests.cs"),
            ],
            ShapeCase.FrameworkReferences.Append(MockCompiler.RuntimeReference),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        // Both tests share the result, so one test's token does not cancel it.
        var driver = CSharpGeneratorDriver.Create([new MockGenerator().AsSourceGenerator()], parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, CancellationToken.None);

        var errors = output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors));
        return driver.GetRunResult();
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "VerificationGlue.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"No VerificationGlue.slnx above {AppContext.BaseDirectory}.");
    }
}
