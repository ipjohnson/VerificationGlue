namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A generic <c>[VerifyTest]</c> method runs once for each set of type arguments that its rows infer, with the type
/// arguments in its test ID and its display name. A closed class derived from a generic test class runs the tests of
/// the generic class with the class's type arguments.
/// </summary>
public class GenericTestSpecs
{
    private const string Swap = """
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        namespace Shop;

        public partial class SwapTests
        {
            [VerifyTest]
            [Row(1, 2)]
            [Row("a", "b")]
            public void Swap_exchanges_the_values<T>(T left, T right) => left.Should().NotBe(right);

            [VerifyTest]
            [Row(1, 2L)]
            public static void Widens<T>(T first, T second) { typeof(T).Should().Be(typeof(long)); first.Should().BeOfType<long>(); }

            [VerifyTest]
            [Row(new[] { 1, 2 })]
            [Row(3)]
            public void Counts<T>(T[] values) where T : struct => values.Should().NotBeEmpty();
        }
        """;

    [VerifyTest]
    public void Rows_of_two_types_register_one_test_for_each_closed_form()
    {
        Assert.Equal(
            [
                ("Shop.SwapTests.Swap_exchanges_the_values<System.Int32>(T,T)#row(System.Int32:1,System.Int32:2)", "Swap_exchanges_the_values<Int32>(left: 1, right: 2)"),
                ("Shop.SwapTests.Swap_exchanges_the_values<System.String>(T,T)#row(System.String:\"a\",System.String:\"b\")", "Swap_exchanges_the_values<String>(left: \"a\", right: \"b\")"),
                ("Shop.SwapTests.Widens<System.Int64>(T,T)#row(System.Int64:1,System.Int64:2)", "Widens<Int64>(first: 1, second: 2)"),
                ("Shop.SwapTests.Counts<System.Int32>(T[])#row(System.Int32[]:[System.Int32:1,System.Int32:2])", "Counts<Int32>(values: [1, 2])"),
            ],
            Registrations.Names(Swap));
    }

    [VerifyTest]
    public async Task Each_closed_form_runs_with_its_own_type_arguments()
    {
        var tests = Registrations.Load(Swap, rewrite: false, new TestGenerator());

        Assert.Equal(4, tests.Count);
        foreach (var test in tests.Values)
        {
            Assert.Empty(await test());
        }
    }

    [VerifyTest]
    public void The_registration_calls_the_method_with_its_type_arguments()
    {
        var registration = Generate(Swap).Single(tree => tree.FilePath.EndsWith("SwapTests.Tests.g.cs", StringComparison.Ordinal)).ToString();

        Assert.Contains(".Swap_exchanges_the_values<int>(", registration);
        Assert.Contains(".Swap_exchanges_the_values<string>(", registration);
        Assert.Contains("global::Shop.SwapTests.Widens<long>(", registration);
        Assert.Contains("methodTypeArguments: new string[] { \"Int32\" }", registration);
    }

    [VerifyTest]
    public void Identical_rows_of_one_closed_form_are_numbered_within_that_form()
    {
        var names = Registrations.Names("""
            using VerificationGlue.Tests;

            namespace Shop;

            public partial class EchoTests
            {
                [VerifyTest]
                [Row(1)]
                [Row(1)]
                [Row(1L)]
                public void Echo<T>(T value) { }
            }
            """);

        Assert.Equal(
            [
                "Shop.EchoTests.Echo<System.Int32>(T)#row(System.Int32:1)",
                "Shop.EchoTests.Echo<System.Int32>(T)#row(System.Int32:1)#2",
                "Shop.EchoTests.Echo<System.Int64>(T)#row(System.Int64:1)",
            ],
            names.Select(name => name.Uid));
    }

    private const string Parsers = """
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        namespace Shop;

        public abstract partial class ParserTests<T>
        {
            protected abstract T Parse(string text);

            [VerifyTest]
            public void Parses() => Parse("7").Should().BeOfType<T>();

            [VerifyTest]
            [Row(7)]
            public void Echoes(T value) => Parse("7").Should().Be(value);

            [VerifyTest]
            [Row(7, "seven")]
            public void Pairs<U>(T value, U name) { Parse("7").Should().Be(value); name.Should().BeOfType<string>(); }
        }

        public partial class Int32ParserTests : ParserTests<int>
        {
            protected override int Parse(string text) => int.Parse(text);
        }

        public partial class Int64ParserTests : ParserTests<long>
        {
            protected override long Parse(string text) => long.Parse(text);
        }
        """;

    [VerifyTest]
    public void A_closed_class_derived_from_a_generic_class_registers_its_tests_under_its_own_name()
    {
        Assert.Equal(
            [
                ("Shop.Int32ParserTests.Echoes(T)#row(System.Int32:7)", "Echoes(value: 7)"),
                ("Shop.Int32ParserTests.Pairs<System.String>(T,U)#row(System.Int32:7,System.String:\"seven\")", "Pairs<String>(value: 7, name: \"seven\")"),
                ("Shop.Int32ParserTests.Parses()", "Parses"),
                ("Shop.Int64ParserTests.Echoes(T)#row(System.Int64:7)", "Echoes(value: 7)"),
                ("Shop.Int64ParserTests.Pairs<System.String>(T,U)#row(System.Int64:7,System.String:\"seven\")", "Pairs<String>(value: 7, name: \"seven\")"),
                ("Shop.Int64ParserTests.Parses()", "Parses"),
            ],
            Registrations.Names(Parsers).Order());
    }

    [VerifyTest]
    public async Task Each_closed_class_runs_the_generic_tests_with_its_type_arguments()
    {
        var tests = Registrations.Load(Parsers, rewrite: false, new TestGenerator());

        Assert.Equal(6, tests.Count);
        foreach (var test in tests.Values)
        {
            Assert.Empty(await test());
        }
    }

    [VerifyTest]
    public void A_generic_class_with_no_closed_derived_class_registers_nothing()
    {
        var trees = Generate("""
            using VerificationGlue.Tests;

            namespace Shop;

            public partial class ParserTests<T>
            {
                [VerifyTest]
                public void Parses() { }

                [VerifyTest]
                public static void Static() { }
            }

            public partial class OrderTests
            {
                [VerifyTest]
                public void Plain() { }
            }
            """);

        Assert.Equal(
            ["Shop.OrderTests.Tests.g.cs"],
            trees.Select(tree => Path.GetFileName(tree.FilePath)).Where(name => name.EndsWith(".Tests.g.cs", StringComparison.Ordinal)));
    }

    private static IEnumerable<Microsoft.CodeAnalysis.SyntaxTree> Generate(string source) =>
        GeneratorHarness.Driver(rewrite: false, new TestGenerator())
            .RunGenerators(GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]))
            .GetRunResult().GeneratedTrees;

    [VerifyTest]
    public void A_generic_method_without_rows_that_close_it_registers_nothing()
    {
        var names = Registrations.Names("""
            using VerificationGlue.Tests;

            namespace Shop;

            public partial class EchoTests
            {
                [VerifyTest]
                [Row(null)]
                public void Untyped<T>(T value) { }

                [VerifyTest]
                public void Unrowed<T>(T value) { }

                [VerifyTest]
                public void Plain() { }
            }
            """);

        Assert.Equal(["Shop.EchoTests.Plain()"], names.Select(name => name.Uid));
    }
}
