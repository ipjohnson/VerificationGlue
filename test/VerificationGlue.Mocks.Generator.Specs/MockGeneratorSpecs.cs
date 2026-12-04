using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using MockSweep;
using VerificationGlue.Mocks.Generator;

namespace VerificationGlue.Mocks.Generator.Specs;

public class MockGeneratorSpecs
{
    [VerifyTest]
    public void Runs_without_output_or_diagnostics()
    {
        var result = GeneratorHarness.Run(new MockGenerator(), "class C { }");

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.GeneratedTrees);
    }

    // MockCompiler, which ShapeSpecs and the sweep use, writes no registry, so Obsolete.cs did not show this.
    [VerifyTest]
    public void The_registry_of_a_mock_of_a_type_obsolete_as_an_error_compiles(CancellationToken cancellationToken)
    {
        const string Source = """
            using VerificationGlue.Mocks;

            [System.Obsolete("Use INew.", error: true)]
            public interface IOld
            {
                int Value();
            }

            public interface ICurrent
            {
                int Value();
            }

            public static class Uses
            {
                [System.Obsolete("Names IOld.")]
                public static IOld Old() => Mock.Of<IOld>();

                public static ICurrent Current() => Mock.Of<ICurrent>();
            }
            """;
        var parseOptions = MockCompiler.ParseOptions.WithFeatures([new("InterceptorsNamespaces", MockEmitter.GeneratedNamespace)]);
        var compilation = CSharpCompilation.Create(
            "ObsoleteCase",
            [CSharpSyntaxTree.ParseText(Source, parseOptions, "Source.cs")],
            ShapeCase.FrameworkReferences.Append(MockCompiler.RuntimeReference),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        CSharpGeneratorDriver.Create([new MockGenerator().AsSourceGenerator()], parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, cancellationToken);

        var errors = output.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors));
        var registry = output.SyntaxTrees.Single(tree => tree.FilePath.EndsWith(RegistryEmitter.HintName, StringComparison.Ordinal)).ToString();
        Assert.Contains("RegisterObsolete();", registry);
        Assert.Contains("[global::System.Obsolete]", registry);
    }

    [VerifyTest]
    public void A_mock_of_several_interfaces_compiles_for_shared_bases_diamonds_generics_and_repeated_types(CancellationToken cancellationToken)
    {
        const string Source = """
            using VerificationGlue.Mocks;

            namespace Shop;

            public interface INamed
            {
                string Name { get; }
                int Rank() => 0;
                event System.EventHandler? Renamed;
            }

            public interface IStore : INamed
            {
                int Count(string customer);
                int INamed.Rank() => 1;
                string this[int index] { get; set; }
            }

            public interface ILog : INamed
            {
                int Count(string customer);
                int INamed.Rank() => 2;
                void Write(ref int position, out string line);
            }

            public interface IRepository<T>
            {
                T Find(int id);
            }

            [System.Obsolete("Use IStore.")]
            public interface IOldStore
            {
                int Size { get; }
            }

            public static class Uses
            {
                public static object Pair() => Mock.Of<IStore, ILog>();
                public static object Three() => Mock.Of<IStore, ILog, IRepository<int>>();
                public static object Generic() => Mock.Of<IRepository<int>, IRepository<string>>();
                public static object WithBase() => Mock.Of<IStore, INamed>();
                public static object Repeated() => Mock.Of<IStore, IStore>();

                [System.Obsolete("Names IOldStore.")]
                public static object Old() => Mock.Of<IStore, IOldStore>();
            }
            """;
        var parseOptions = MockCompiler.ParseOptions.WithFeatures([new("InterceptorsNamespaces", MockEmitter.GeneratedNamespace)]);
        var compilation = CSharpCompilation.Create(
            "SeveralInterfacesCase",
            [CSharpSyntaxTree.ParseText(Source, parseOptions, "Source.cs")],
            ShapeCase.FrameworkReferences.Append(MockCompiler.RuntimeReference),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        CSharpGeneratorDriver.Create([new MockGenerator().AsSourceGenerator()], parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, cancellationToken);

        var errors = output.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors));

        string Generated(string hintName) =>
            output.SyntaxTrees.Single(tree => Path.GetFileName(tree.FilePath) == hintName).ToString();

        var pair = Generated("Shop_IStore_And_Shop_ILog_Mock.g.cs");
        Assert.Contains("class Shop_IStore_And_Shop_ILog_Mock : global::Shop.IStore, global::Shop.ILog, global::VerificationGlue.Mocks.IMock", pair);
        Assert.Contains("int global::Shop.IStore.Count(string customer)", pair);
        Assert.Contains("int global::Shop.ILog.Count(string customer)", pair);
        Assert.Contains("int global::Shop.INamed.Rank()", pair);
        Assert.DoesNotContain("_Setup", pair);
        Assert.DoesNotContain("MockExtensions", pair);
        Assert.Contains("[\"Shop_IStore_Mock\"] = new int[] {", pair);
        Assert.Contains("[\"Shop_ILog_Mock\"] = new int[] {", pair);

        Assert.Contains("MockAdapter.Of(mock, \"Shop_ILog_Mock\")", Generated("Shop_ILog_Mock.g.cs"));
        Assert.Contains("class Shop_IStore_And_Shop_IStore_Mock : global::Shop.IStore, global::VerificationGlue.Mocks.IMock", Generated("Shop_IStore_And_Shop_IStore_Mock.g.cs"));
        Assert.Contains("[global::System.Obsolete]", Generated("Shop_IStore_And_Shop_IOldStore_Mock.g.cs"));

        var registry = Generated(RegistryEmitter.HintName);
        Assert.Contains("Register<global::Shop.IStore, global::Shop.ILog>(static () => new Shop_IStore_And_Shop_ILog_Mock());", registry);
        Assert.Contains(
            "Register<global::Shop.IStore, global::Shop.ILog, global::Shop.IRepository<int>>(static () => new Shop_IStore_And_Shop_ILog_And_Shop_IRepository_1_System_Int32_Mock());",
            registry);
        Assert.Contains("Register<global::Shop.IRepository<int>, global::Shop.IRepository<string>>(", registry);
        Assert.Contains("Register<global::Shop.IStore, global::Shop.INamed>(", registry);
        Assert.Contains("Register<global::Shop.IStore>(static () => new Shop_IStore_Mock());", registry);
    }
}
