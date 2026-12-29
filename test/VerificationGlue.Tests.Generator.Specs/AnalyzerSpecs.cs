using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

public class AnalyzerSpecs
{
    [VerifyTest]
    public async Task Runnable_tests_report_nothing()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            namespace Shop;

            [Tagged("class", Weight = 2)]
            public partial class OrderTests
            {
                [VerifyTest]
                [Tagged("method", Kinds = new[] { typeof(int), typeof(List<>) }, Level = Level.High)]
                public void Plain() { }

                [VerifyTest]
                public static async ValueTask Async(CancellationToken token, TestContext context) => await Task.Yield();

                public class Nested
                {
                    [VerifyTest]
                    public Task<int> Returns_a_value() => Task.FromResult(1);
                }
            }

            public enum Level { Low, High }

            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
            public sealed class TaggedAttribute(string name) : Attribute
            {
                public string Name { get; } = name;
                public int Weight { get; set; }
                public Type[]? Kinds { get; set; }
                public Level Level;
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    [Row("internal void M() { }", "is not public")]
    [Row("public void M<T>() { }", "is generic, and a test needs data rows to close it")]
    [Row("[Row(1)] public void M<T, U>(T value) { }", "is generic, and no parameter's type uses its type parameter U, so the row values cannot fix it")]
    [Row("[RowSource(nameof(Cases))] public void M<T>(T value) { } public static IEnumerable<int> Cases => [1];", "is generic, and the generator takes its type arguments only from [Row] values, not from a [RowSource]")]
    [Row("public void M<T>([Values(1, 2)] T value) { }", "is generic, and the generator takes its type arguments only from [Row] values, not from [Values]")]
    [Row("[Cases] public void M<T>(T value) { } public sealed class CasesAttribute : Attribute, ITestDataSource { public IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context) => throw null!; }", "is generic, and its data source attribute gives values whose types are known only at run time")]
    [Row("public async void M() { await Task.Yield(); }", "is async void, so the runner cannot wait for it")]
    [Row("public int M() => 1;", "does not return void, Task or ValueTask")]
    [Row("public void M(ref int value) { }", "has a ref, out or in parameter")]
    [Row("public void M(Span<int> values) { }", "has the parameter values, whose type cannot be passed as an object")]
    public async Task A_method_the_runner_cannot_call_reports_VGT0004(string method, string reason)
    {
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                {{method}}
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0004", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal($"The [VerifyTest] method 'M' {reason}, so the runner does not register it", diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("internal abstract class OrderTests { [VerifyTest] public void M() { } }", "is in the abstract class OrderTests, and no concrete test class derives from it")]
    [Row("public class Outer { internal abstract class OrderTests { [VerifyTest] public void M() { } } public abstract class Other : OrderTests; }", "is in the abstract class OrderTests, and no concrete test class derives from it")]
    [Row("public class OrderTests<T> { [VerifyTest] public void M() { } }", "is in the generic type OrderTests, and no closed test class derives from it")]
    [Row("public class OrderTests<T> { [VerifyTest] public void M() { } } public class MemoryOrderTests<T> : OrderTests<T>;", "is in the generic type OrderTests, and no closed test class derives from it")]
    [Row("public class OrderTests<T> { [VerifyTest] public static void M() { } } public class MemoryOrderTests : OrderTests<int>;", "is in the generic type OrderTests, and a static test is not inherited, so no closed class runs it")]
    [Row("public class Outer<T> { public class OrderTests { [VerifyTest] public void M() { } } }", "is in the generic type Outer, and no closed test class derives from it")]
    [Row("public class Outer { private class OrderTests { [VerifyTest] public void M() { } } }", "is in OrderTests, which generated code cannot reach")]
    [Row("public interface IOrderTests { [VerifyTest] void M(); }", "is not declared in a class or a struct")]
    [Row("public interface IOrderTests { [VerifyTest] public void M() { } }", "is not declared in a class or a struct")]
    [Row("public interface IOrderTests { [VerifyTest] public static void M() { } }", "is not declared in a class or a struct")]
    public async Task A_class_the_runner_cannot_use_reports_VGT0004(string type, string reason)
    {
        var diagnostics = await Analyze("using VerificationGlue.Tests;\n" + type);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0004", diagnostic.Id);
        Assert.Contains(reason, diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("public abstract class OrderTests { [VerifyTest] public void M() { } }")]
    [Row("internal abstract class OrderTests { [VerifyTest] public void M() { } } internal sealed class MemoryOrderTests : OrderTests;")]
    [Row("internal abstract class OrderTests { [VerifyTest] public void M() { } } internal abstract class Middle : OrderTests; internal sealed class MemoryOrderTests : Middle;")]
    public async Task A_test_of_an_abstract_class_reports_nothing_when_a_class_can_derive_from_it(string types)
    {
        Assert.Empty(await Analyze("using VerificationGlue.Tests;\n" + types));
    }

    [VerifyTest]
    [Row("public class OrderTests<T> { [VerifyTest] public void M() { } } public sealed class MemoryOrderTests : OrderTests<int>;")]
    [Row("internal abstract class OrderTests<T> { [VerifyTest] public void M(T value) { } } internal class Middle<T> : OrderTests<T>; internal sealed class MemoryOrderTests : Middle<string>;")]
    [Row("public class Outer<T> { public class OrderTests { [VerifyTest] public void M() { } } } public sealed class MemoryOrderTests : Outer<int>.OrderTests;")]
    [Row("public class OrderTests { [VerifyTest] [Row(1)] [Row(\"a\")] public void M<T>(T value) { } }")]
    public async Task A_generic_test_reports_nothing_when_a_closed_class_or_its_rows_close_it(string types)
    {
        Assert.Empty(await Analyze("using VerificationGlue.Tests;\n" + types));
    }

    [VerifyTest]
    [Row("[Row(null)]", "public void M<T>(T value) { }", "gives no value from which to infer the type argument T")]
    [Row("[Row(1)]", "public void M<T>(int count, T value) { }", "gives no value from which to infer the type argument T")]
    [Row("[Row(1, \"a\")]", "public void M<T>(T left, T right) { }", "gives values of the types int and string for the type argument T, and none of these types takes the others")]
    [Row("[Row(\"a\")]", "public void M<T>(T value) where T : struct { }", "infers string for the type argument T, which breaks the constraint 'where T : struct'")]
    [Row("[Row(1)]", "public void M<T>(T value) where T : class { }", "infers int for the type argument T, which breaks the constraint 'where T : class'")]
    [Row("[Row(1)]", "public void M<T>(T value) where T : System.IDisposable { }", "infers int for the type argument T, which breaks the constraint 'where T : System.IDisposable'")]
    [Row("[Row(null, 1)]", "public void M<T>(T first, T second) { }", "gives null for the parameter 'first' of type int")]
    public async Task A_row_that_cannot_close_a_generic_method_reports_VGT0002(string row, string method, string reason)
    {
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                {{row}}
                {{method}}
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0002", diagnostic.Id);
        Assert.Equal($"The [Row] on 'M' {reason}, so the row is not registered", diagnostic.GetMessage());
    }

    [VerifyTest]
    public async Task Identical_rows_of_a_generic_method_with_different_metadata_report_VGT0001()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                [Row(1, DisplayName = "one")]
                [Row(1, DisplayName = "uno")]
                [Row(1L)]
                public void M<T>(T value) { }
            }
            """);

        Assert.Equal(["VGT0001", "VGT0001"], diagnostics.Select(diagnostic => diagnostic.Id));
        Assert.All(diagnostics, diagnostic => Assert.Contains("OrderTests.M<System.Int32>(T)#row(System.Int32:1)", diagnostic.GetMessage()));
    }

    [VerifyTest]
    public async Task A_derived_test_with_the_name_and_parameters_of_an_inherited_test_reports_VGT0001()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public abstract class OrderTests
            {
                [VerifyTest]
                public void M() { }
            }

            public sealed class MemoryOrderTests : OrderTests
            {
                [VerifyTest]
                public new void M() { }
            }
            """);

        Assert.Equal(["VGT0001", "VGT0001"], diagnostics.Select(diagnostic => diagnostic.Id));
        Assert.All(diagnostics, diagnostic => Assert.Contains("MemoryOrderTests.M()", diagnostic.GetMessage()));
    }

    [VerifyTest]
    public async Task An_override_with_VerifyTest_replaces_the_inherited_test_and_reports_nothing()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public abstract class OrderTests
            {
                [VerifyTest]
                public virtual void M() { }
            }

            public sealed class MemoryOrderTests : OrderTests
            {
                [VerifyTest]
                public override void M() { }
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public async Task A_row_that_does_not_fit_in_an_inherited_test_reports_VGT0002_once()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public abstract class OrderTests
            {
                [VerifyTest]
                [Row("two")]
                public void M(int quantity) { }
            }

            public sealed class MemoryOrderTests : OrderTests;

            public sealed class SqlOrderTests : OrderTests;
            """);

        Assert.Equal("VGT0002", Assert.Single(diagnostics).Id);
    }

    [VerifyTest]
    public async Task A_method_that_reports_VGT0004_is_not_registered(CancellationToken cancellationToken)
    {
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", "using VerificationGlue.Tests;\npublic partial class OrderTests { [VerifyTest] internal void M() { } [VerifyTest] public void N() { } }")]);

        var result = GeneratorHarness.Driver(new TestGenerator()).RunGenerators(input, cancellationToken).GetRunResult();

        var registration = result.GeneratedTrees.Single(tree => tree.FilePath.EndsWith("OrderTests.Tests.g.cs", StringComparison.Ordinal)).ToString();
        Assert.Contains("\"OrderTests.N()\"", registration);
        Assert.DoesNotContain("\"OrderTests.M()\"", registration);
        await Task.CompletedTask;
    }

    [VerifyTest]
    public async Task A_method_declared_in_an_interface_is_not_registered(CancellationToken cancellationToken)
    {
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", """
            using VerificationGlue.Tests;

            public interface IOrderTests
            {
                [VerifyTest]
                void M();

                [VerifyTest]
                public void N() { }
            }

            public partial class OrderTests : IOrderTests
            {
                public void M() { }
            }
            """)]);

        var result = GeneratorHarness.Driver(new TestGenerator()).RunGenerators(input, cancellationToken).GetRunResult();

        Assert.DoesNotContain(result.GeneratedTrees, tree => tree.ToString().Contains("TestRegistry.AddClass(", StringComparison.Ordinal));
        await Task.CompletedTask;
    }

    [VerifyTest]
    [Row("private sealed class SecretAttribute : Attribute { }", "[Secret]", "OrderTests.SecretAttribute", "the generated registration cannot access OrderTests.SecretAttribute")]
    [Row("", "[Missing]", "Missing", "its type cannot be resolved. Another source generator may produce it, and this generator cannot see that output")]
    public async Task An_attribute_the_registration_cannot_create_reports_VGT0006(string declaration, string usage, string name, string reason)
    {
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                {{declaration}}

                [VerifyTest]
                {{usage}}
                public void M() { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics, diagnostic => diagnostic.Id == "VGT0006");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal($"The attribute '{name}' is not passed to extension points, because {reason}", diagnostic.GetMessage());
    }

    // The test class is nested in the attribute class, so the usage compiles with a private constructor
    // or type of the attribute, which the generated registration cannot reach.
    [VerifyTest]
    [Row("private TaggedAttribute(int weight) { }", "[Tagged(2)]", "the generated registration cannot access its constructor")]
    [Row("private sealed class Secret { }", "[Tagged(Kind = typeof(Secret))]", "an argument cannot be written as C#")]
    public async Task An_attribute_argument_the_registration_cannot_write_reports_VGT0006_and_the_test_runs_without_it(string member, string usage, string reason, CancellationToken cancellationToken)
    {
        var source = $$"""
            using VerificationGlue.Tests;

            public sealed class TaggedAttribute : Attribute
            {
                public TaggedAttribute() { }

                public Type? Kind;

                {{member}}

                public partial class OrderTests
                {
                    [VerifyTest]
                    {{usage}}
                    public void M() { }
                }
            }
            """;
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        Assert.Empty(input.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        var diagnostics = await Analyze(source);
        var registration = GeneratorHarness.Driver(new TestGenerator()).RunGenerators(input, cancellationToken).GetRunResult()
            .GeneratedTrees.Single(tree => tree.FilePath.EndsWith("OrderTests.Tests.g.cs", StringComparison.Ordinal)).ToString();

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0006", diagnostic.Id);
        Assert.Equal($"The attribute 'TaggedAttribute' is not passed to extension points, because {reason}", diagnostic.GetMessage());
        Assert.Contains("\"TaggedAttribute.OrderTests.M()\"", registration);
        Assert.DoesNotContain("TaggedAttribute(", registration);
    }

    // The registration writes types with global::, which cannot reach an assembly referenced only
    // through an extern alias. [assembly: GenerateMock(typeof(V1::Vendor.IGateway))] is one such use.
    [VerifyTest]
    [Row("typeof(First::Vendor.Item)")]
    [Row("typeof(System.Collections.Generic.List<First::Vendor.Item>)")]
    [Row("typeof(First::Vendor.Item[])")]
    public async Task An_argument_from_an_extern_aliased_assembly_reports_VGT0006_and_the_registration_compiles(string argument, CancellationToken cancellationToken)
    {
        var library = Library("namespace Vendor { public sealed class Item { } }", "First").WithAliases(["First"]);
        var source = $$"""
            extern alias First;
            using VerificationGlue.Tests;

            [assembly: Tagged({{argument}})]

            public sealed class TaggedAttribute(System.Type kind) : System.Attribute
            {
                public System.Type Kind { get; } = kind;
            }

            public partial class OrderTests
            {
                [VerifyTest]
                public void M() { }
            }
            """;
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)], library);

        GeneratorHarness.Driver(new TestGenerator()).RunGeneratorsAndUpdateCompilation(input, out var output, out _, cancellationToken);

        var diagnostic = Assert.Single(await Analyze(source, library));
        Assert.Equal("The attribute 'TaggedAttribute' is not passed to extension points, because an argument cannot be written as C#", diagnostic.GetMessage());
        Assert.Empty(output.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    // C# accepts only a public field or a public read-write property as a named argument (CS0617), so the
    // name binds to a member the registration can set. A private member that hides it does not change that.
    [VerifyTest]
    public async Task A_named_argument_hidden_by_a_private_member_is_passed_to_extension_points(CancellationToken cancellationToken)
    {
        var source = """
            using VerificationGlue.Tests;

            public class BaseTagAttribute : Attribute
            {
                public int Weight;
            }

            public sealed class TaggedAttribute : BaseTagAttribute
            {
                private new int Weight;
            }

            public partial class OrderTests
            {
                [VerifyTest]
                [Tagged(Weight = 2)]
                public void M() { }
            }
            """;
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);

        GeneratorHarness.Driver(new TestGenerator()).RunGeneratorsAndUpdateCompilation(input, out var output, out _, cancellationToken);

        Assert.Empty(await Analyze(source));
        Assert.Empty(output.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        var registration = output.SyntaxTrees.Single(tree => tree.FilePath.EndsWith("OrderTests.Tests.g.cs", StringComparison.Ordinal)).ToString();
        Assert.Contains("new global::TaggedAttribute() { Weight = 2 }", registration);
    }

    [VerifyTest]
    public async Task A_file_local_attribute_reports_VGT0006()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            file sealed class LocalAttribute : Attribute { }

            [Local]
            public partial class OrderTests
            {
                [VerifyTest]
                public void M() { }

                [VerifyTest]
                public void N() { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0006", diagnostic.Id);
    }

    [VerifyTest]
    public async Task Tests_with_the_same_id_report_VGT0001()
    {
        var first = Library("namespace Vendor { public sealed class Item { } }", "First");
        var second = Library("namespace Vendor { public sealed class Item { } }", "Second");

        var diagnostics = await Analyze(
            """
            extern alias First;
            extern alias Second;
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                public void M(First::Vendor.Item item) { }

                [VerifyTest]
                public void M(Second::Vendor.Item item) { }
            }
            """,
            first.WithAliases(["First"]),
            second.WithAliases(["Second"]));

        Assert.Equal(2, diagnostics.Length);
        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("VGT0001", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
            Assert.Equal("The test ID 'OrderTests.M(Vendor.Item)' is also the ID of another test. Each test ID must be unique.", diagnostic.GetMessage());
        });
    }

    [VerifyTest]
    public async Task Identical_rows_with_a_different_display_name_skip_or_traits_report_VGT0001(CancellationToken cancellationToken)
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                [Row(2, 10)]
                [Row(2, 10, DisplayName = "a small order")]
                [Row(3, 10, Skip = "not decided")]
                [Row(3, 10, Skip = "not decided")]
                [Row(4, 10, Traits = new[] { "Size=Small" })]
                [Row(4, 10, Traits = new[] { "Size=Large" })]
                public void Totals(int qty, int price) { }
            }
            """);

        Assert.Equal(
            [
                ("[Row(2, 10)]", "OrderTests.Totals(System.Int32,System.Int32)#row(System.Int32:2,System.Int32:10)"),
                ("[Row(2, 10, DisplayName = \"a small order\")]", "OrderTests.Totals(System.Int32,System.Int32)#row(System.Int32:2,System.Int32:10)"),
                ("[Row(4, 10, Traits = new[] { \"Size=Small\" })]", "OrderTests.Totals(System.Int32,System.Int32)#row(System.Int32:4,System.Int32:10)"),
                ("[Row(4, 10, Traits = new[] { \"Size=Large\" })]", "OrderTests.Totals(System.Int32,System.Int32)#row(System.Int32:4,System.Int32:10)"),
            ],
            diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic =>
            {
                Assert.Equal("VGT0001", diagnostic.Id);
                var message = diagnostic.GetMessage();
                return (
                    "[" + diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan) + "]",
                    message.Substring("The test ID '".Length, message.IndexOf("' is also", StringComparison.Ordinal) - "The test ID '".Length));
            }));
    }

    [VerifyTest]
    [Row("[Row(\"two\", 10)]", "gives \"two\" (string) for the parameter 'qty' of type int")]
    [Row("[Row(2.5, 10)]", "gives 2.5 (double) for the parameter 'qty' of type int")]
    [Row("[Row(2, 10L)]", "gives 10 (long) for the parameter 'price' of type int")]
    [Row("[Row(null, 10)]", "gives null for the parameter 'qty' of type int")]
    [Row("[Row(2, 10, \"note\", 4)]", "has 4 values, but the method has 3 parameters")]
    [Row("[Row]", "has no values")]
    [Row("[Row(300, 10)]", "gives 300 (int) for the parameter 'qty' of type byte")]
    [Row("[Row(2, 10, Traits = new[] { \"Slow\" })]", "has the trait \"Slow\", which is not written \"Name=Value\"")]
    [Row("[Row(2, 10, Traits = new[] { \"=Slow\" })]", "has the trait \"=Slow\", which is not written \"Name=Value\"")]
    [Row("[Row(2, 10, Traits = new string?[] { null })]", "has the trait null, which is not written \"Name=Value\"")]
    [Row("[Row(2, 10, Categories = new string?[] { null })]", "has the category null, which is not a category name")]
    public async Task A_row_that_does_not_match_its_parameters_reports_VGT0002(string row, string reason, CancellationToken cancellationToken)
    {
        var type = row.Contains("300", StringComparison.Ordinal) ? "byte" : "int";
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                [Row(1, 1)]
                {{row}}
                public void Totals({{type}} qty, int price, string? note) { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0002", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal($"The [Row] on 'Totals' {reason}, so the row is not registered", diagnostic.GetMessage());
        Assert.Equal(row, "[" + diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan) + "]");
    }

    [VerifyTest]
    [Row("[Values(1, \"two\")] int qty, [Values(10)] int price, string note", "[Values(1, \"two\")]", "gives \"two\" (string) for the parameter 'qty' of type int")]
    [Row("[Values(1)] int qty, [Values(10, null)] int price, string note", "[Values(10, null)]", "gives null for the parameter 'price' of type int")]
    [Row("[Values(1)] int qty, [Values(300)] byte price, string note", "[Values(300)]", "gives 300 (int) for the parameter 'price' of type byte")]
    [Row("[Values(1)] int qty, [Values] int price, string note", "[Values]", "has no values for the parameter 'price' of type int")]
    [Row("[Values(1)] int qty, int price, [Values(\"a\")] string note", "[Values(\"a\")]", "gives values to the parameter 'note', but the parameter 'price' before it has none")]
    [Row("int qty, [Values(10)] int price, string note", "[Values(10)]", "gives values to the parameter 'price', but the parameter 'qty' before it has none")]
    public async Task A_values_list_that_does_not_match_its_parameter_reports_VGT0002(string parameters, string values, string reason, CancellationToken cancellationToken)
    {
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                public void Totals({{parameters}}) { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0002", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal($"The [Values] on 'Totals' {reason}, so no combination is registered", diagnostic.GetMessage());
        Assert.Equal(values, "[" + diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan) + "]");
    }

    [VerifyTest]
    public async Task A_combination_equal_to_a_row_with_a_display_name_reports_VGT0001(CancellationToken cancellationToken)
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                [Row(2, 10, DisplayName = "a small order")]
                public void Totals([Values(2, 3)] int qty, [Values(10)] int price) { }
            }
            """);

        Assert.Equal(
            ["[Row(2, 10, DisplayName = \"a small order\")]", "[Values(2, 3)]"],
            diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic =>
            {
                Assert.Equal("VGT0001", diagnostic.Id);
                Assert.Contains("'OrderTests.Totals(System.Int32,System.Int32)#row(System.Int32:2,System.Int32:10)'", diagnostic.GetMessage(), StringComparison.Ordinal);
                return "[" + diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan) + "]";
            }));
    }

    [VerifyTest]
    [Row("[Row(5)]", "(string database, int port)", "gives 5 (int) for the parameter 'database' of type string")]
    [Row("[Row(\"SqlServer\", null)]", "(string database, int port)", "gives null for the parameter 'port' of type int")]
    [Row("[Row(\"SqlServer\", 1433, 3)]", "(string database, int port)", "has 3 values, but the constructor has 2 parameters")]
    [Row("[Row(\"SqlServer\")]", "", "has 1 value, but the constructor has 0 parameters")]
    [Row("[Row(\"SqlServer\", Traits = new[] { \"Sql\" })]", "(string database)", "has the trait \"Sql\", which is not written \"Name=Value\"")]
    public async Task A_class_row_that_does_not_fit_the_constructor_reports_VGT0002(string row, string constructor, string reason, CancellationToken cancellationToken)
    {
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Tests;

            {{row}}
            public partial class OrderStoreTests{{constructor}}
            {
                [VerifyTest]
                public void Saves_an_order() { }

                [VerifyTest]
                public void Loads_an_order() { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0002", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal($"The [Row] on 'OrderStoreTests' {reason}, so no test of the class row is registered", diagnostic.GetMessage());
        Assert.Equal(row, "[" + diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan) + "]");
    }

    [VerifyTest]
    public async Task A_class_row_on_a_static_class_reports_VGT0002()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            [Row("SqlServer")]
            public static partial class OrderStoreTests
            {
                [VerifyTest]
                public static void Saves_an_order() { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0002", diagnostic.Id);
        Assert.Equal("The [Row] on 'OrderStoreTests' is on a static class, which has no constructor to take its values, so no test of the class row is registered", diagnostic.GetMessage());
    }

    [VerifyTest]
    public async Task Identical_class_rows_with_different_metadata_report_VGT0001(CancellationToken cancellationToken)
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            [Row("SqlServer")]
            [Row("SqlServer", DisplayName = "SQL Server")]
            [Row("Postgres")]
            public partial class OrderStoreTests(string database)
            {
                [VerifyTest]
                public void Saves_an_order() { }
            }
            """);

        Assert.Equal(
            ["[Row(\"SqlServer\")]", "[Row(\"SqlServer\", DisplayName = \"SQL Server\")]"],
            diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic =>
            {
                Assert.Equal("VGT0001", diagnostic.Id);
                Assert.Contains("'OrderStoreTests#class-row(System.String:\"SqlServer\")'", diagnostic.GetMessage(), StringComparison.Ordinal);
                return "[" + diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan) + "]";
            }));
    }

    [VerifyTest]
    public async Task Class_rows_that_fit_report_nothing()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            [Row("SqlServer", 1433)]
            [Row("Postgres")]
            public partial class OrderStoreTests(string database, int port = 5432)
            {
                [VerifyTest]
                [Row(2)]
                public void Totals(int quantity) { }

                [VerifyTest]
                public static void Runs_once_for_each_class_row() { }
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    [Row(10, 10, 10, null)]
    [Row(11, 10, 10, "1,100")]
    public async Task More_than_1000_combinations_report_VGT0019_and_register_each_one(int first, int second, int third, string? count)
    {
        static string Values(int count) => "[Values(" + string.Join(", ", Enumerable.Range(0, count)) + ")]";
        var source = $$"""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                public void Rounds({{Values(first)}} int units, {{Values(second)}} int tenths, {{Values(third)}} int hundredths) { }
            }
            """;
        var diagnostics = await Analyze(source);

        if (count is null)
        {
            Assert.Empty(diagnostics);
        }
        else
        {
            var diagnostic = Assert.Single(diagnostics);
            Assert.Equal("VGT0019", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.Equal($"The [Values] on 'Rounds' give {count} combinations, which is more than 1,000. Each one is registered as a test.", diagnostic.GetMessage());
        }

        Assert.Equal(first * second * third, Registrations.Names(source).Length);
    }

    /// <summary>A source with <paramref name="declarations"/> in the namespace <c>Shop</c>, beside an <c>IOwnProcessMiddleware</c> attribute <c>[TempFolder]</c>.</summary>
    private static string OwnProcessSource(string declarations, string assemblyAttributes = "") => $$"""
        using VerificationGlue.Tests;

        {{assemblyAttributes}}

        namespace Shop;

        [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
        public sealed class TempFolderAttribute : Attribute, IOwnProcessMiddleware
        {
            public ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next) => next();
        }

        {{declarations}}
        """;

    [VerifyTest]
    [Row(
        "public partial class RegionTests { [VerifyTest] [EnvVar(\"SHOP_REGION\", \"eu-west\")] public void Reads_the_region() { } }",
        "[EnvVar(\"SHOP_REGION\", \"eu-west\")]",
        "The [EnvVar] on Shop.RegionTests.Reads_the_region never runs")]
    [Row(
        "[TempFolder] public partial class RegionTests { [VerifyTest] public void Reads_the_region() { } [VerifyTest] public void Writes_the_region() { } }",
        "[TempFolder]",
        "The [TempFolder] on Shop.RegionTests never runs")]
    [Row(
        "[EnvVar(\"SHOP_REGION\", null)] public abstract class RegionBase { } public partial class RegionTests : RegionBase { [VerifyTest] public void Reads_the_region() { } }",
        "[EnvVar(\"SHOP_REGION\", null)]",
        "The [EnvVar] on Shop.RegionBase never runs")]
    [Row(
        "[OwnProcess] public partial class RegionTests { [VerifyTest] public void Reads_the_region() { } } public partial class OtherTests { [VerifyTest] [TempFolder] public void Writes() { } }",
        "[TempFolder]",
        "The [TempFolder] on Shop.OtherTests.Writes never runs")]
    public async Task An_own_process_middleware_attribute_on_tests_without_OwnProcess_reports_VGT0020(string declarations, string attribute, string start, CancellationToken cancellationToken)
    {
        var diagnostics = await Analyze(OwnProcessSource(declarations));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0020", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(start + ", because no test it applies to has [OwnProcess]. It runs in the runner's process around the child process of a test with [OwnProcess].", diagnostic.GetMessage());
        Assert.Equal(attribute, "[" + diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan) + "]");
    }

    [VerifyTest]
    [Row("public partial class RegionTests { [VerifyTest] [OwnProcess] [EnvVar(\"SHOP_REGION\", \"eu-west\")] [TempFolder] public void Reads_the_region() { } }", "")]
    [Row("[OwnProcess] [EnvVar(\"SHOP_REGION\", \"eu-west\")] [TempFolder] public partial class RegionTests { [VerifyTest] public void Reads_the_region() { } }", "")]
    [Row("[EnvVar(\"SHOP_REGION\", \"eu-west\")] public partial class RegionTests { [VerifyTest] [OwnProcess] public void Reads_the_region() { } [VerifyTest] public void Totals() { } }", "")]
    [Row("[OwnProcess] public abstract class RegionBase { } [TempFolder] public partial class RegionTests : RegionBase { [VerifyTest] [EnvVar(\"SHOP_REGION\", null)] public void Reads_the_region() { } }", "")]
    [Row("public abstract class RegionBase { [VerifyTest] [TempFolder] public void Reads_the_region() { } } [OwnProcess] public partial class RegionTests : RegionBase { } public partial class OtherRegionTests : RegionBase { }", "")]
    [Row("public partial class RegionTests { [VerifyTest] public void Reads_the_region() { } }", "[assembly: EnvVar(\"SHOP_REGION\", \"eu-west\")] [assembly: Shop.TempFolder]")]
    public async Task An_own_process_middleware_attribute_that_a_test_with_OwnProcess_runs_reports_nothing(string declarations, string assemblyAttributes)
    {
        var diagnostics = await Analyze(OwnProcessSource(declarations, assemblyAttributes));

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    [Row("[RowSource(\"Missing\")]", "names 'Missing', which is not a method, property or field of OrderTests")]
    [Row("[RowSource(\"\")]", "names no member")]
    [Row("[RowSource(nameof(Instance))]", "names 'Instance', which is not static")]
    [Row("[RowSource(nameof(Hidden))]", "names 'Hidden', which is private, so the generated registration cannot read it")]
    [Row("[RowSource(nameof(Filtered))]", "names the method 'Filtered', which needs 1 argument, but the [RowSource] gives 0")]
    [Row("[RowSource(nameof(Filtered), 1, 2)]", "names the method 'Filtered', which takes 1 argument, but the [RowSource] gives 2")]
    [Row("[RowSource(nameof(Filtered), \"a\")]", "names the method 'Filtered', but the [RowSource] gives \"a\" (string) for the parameter 'min' of type int")]
    [Row("[RowSource(nameof(Generic))]", "names the method 'Generic', which has type parameters")]
    [Row("[RowSource(nameof(Counted), 1)]", "names the method 'Counted', which has a ref, out or in parameter")]
    [Row("[RowSource(nameof(Between), 1.5)]", "names the method 'Between', which has no overload that takes (1.5)")]
    [Row("[RowSource(nameof(Words), 1)]", "names the field 'Words' and gives it arguments, which only a method takes")]
    [Row("[RowSource(nameof(Count))]", "names 'Count', which returns int, not IEnumerable<T> or IAsyncEnumerable<T> of the row values")]
    [Row("[RowSource(nameof(Words))]", "names 'Words', whose rows give string for the parameter 'qty' of type int")]
    [Row("[RowSource(nameof(Longs))]", "names 'Longs', whose rows give long for the parameter 'qty' of type int")]
    [Row("[RowSource(nameof(Triples))]", "names 'Triples', whose rows have 3 values, but the method has 2 parameters")]
    [Row("[RowSource(\"Missing\", MemberType = typeof(OrderCases))]", "names 'Missing', which is not a method, property or field of OrderCases")]
    [Row("[RowSource(\"Hidden\", MemberType = typeof(OrderCases))]", "names 'Hidden', which is private, so the generated registration cannot read it")]
    [Row("[RowSource(\"Guarded\", MemberType = typeof(OrderCases))]", "names 'Guarded', which is protected, so the generated registration cannot read it")]
    [Row("[RowSource(nameof(OrderCases.Reader), MemberType = typeof(OrderCases))]", "names 'Reader', which is private, so the generated registration cannot read it")]
    [Row("[RowSource(nameof(OrderCases.Above), \"a\", MemberType = typeof(OrderCases))]", "names the method 'Above', but the [RowSource] gives \"a\" (string) for the parameter 'min' of type int")]
    [Row("[RowSource(\"Length\", MemberType = typeof(int[]))]", "names a member of int[], which is not a class, struct or interface")]
    [Row("[RowSource(\"Rows\", MemberType = typeof(Cases<>))]", "names a member of Cases<>, which is an open generic type")]
    public async Task A_row_source_that_is_missing_or_has_the_wrong_shape_reports_VGT0005(string source, string reason, CancellationToken cancellationToken)
    {
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Tests;

            public class OrderCases
            {
                private static IEnumerable<int> Hidden => [1];
                protected static IEnumerable<int> Guarded => [1];
                public static IEnumerable<int> Reader { private get => [1]; set { } }
                public static IEnumerable<int> Above(int min) => [min];
            }

            public static class Cases<T>
            {
                public static IEnumerable<T> Rows => [];
            }

            public partial class OrderTests
            {
                public IEnumerable<int> Instance => [1];
                private static IEnumerable<int> Hidden => [1];
                public static IEnumerable<int> Filtered(int min) => [min];
                public static IEnumerable<T> Generic<T>() => [];
                public static IEnumerable<int> Counted(ref int count) => [count];
                public static IEnumerable<int> Between(int low, int high) => [low, high];
                public static IEnumerable<int> Between(string range) => [range.Length];
                public static int Count => 1;
                public static string[] Words = ["a"];
                public static IEnumerable<long> Longs() => [1L];
                public static IEnumerable<(int, int, int)> Triples() => [(1, 2, 3)];

                [VerifyTest]
                {{source}}
                public void Totals(int qty, int price) { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0005", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal($"The [RowSource] on 'Totals' {reason}, so its rows are not registered", diagnostic.GetMessage());
        Assert.Equal(source, "[" + diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan) + "]");
    }

    [VerifyTest]
    public async Task A_row_source_in_a_type_that_the_registration_cannot_reach_reports_VGT0005()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                private static class Secret
                {
                    public static IEnumerable<int> Rows => [1];
                }

                [VerifyTest]
                [RowSource(nameof(Secret.Rows), MemberType = typeof(Secret))]
                public void Totals(int qty) { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics, diagnostic => diagnostic.Id == "VGT0005");
        Assert.Equal("The [RowSource] on 'Totals' names a member of OrderTests.Secret, which the generated registration cannot reach, so its rows are not registered", diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("public void Rejects(int qty)", "has the first parameter 'qty' of type int, which is neither InvalidCase<T> nor T, because int is not a class or struct whose members have rules")]
    [Row("public void Rejects(InvalidCase<string> invalid)", "has the first parameter 'invalid' of type VerificationGlue.Data.InvalidCase<string>, which is neither InvalidCase<T> nor T, because string is not a class or struct whose members have rules")]
    [Row("public void Rejects(IOrder order)", "has the first parameter 'order' of type IOrder, which is neither InvalidCase<T> nor T, because IOrder is not a class or struct whose members have rules")]
    [Row("public void Rejects(BaseOrder order)", "has the first parameter 'order' of type BaseOrder, which is neither InvalidCase<T> nor T, because BaseOrder is abstract")]
    [Row("public void Rejects(TestContext context)", "has the first parameter 'context' of type VerificationGlue.Tests.TestContext, which is neither InvalidCase<T> nor T, because VerificationGlue.Tests.TestContext is a type of .NET or of VerificationGlue, not of the project")]
    [Row("public void Rejects(CancellationToken token)", "has the first parameter 'token' of type System.Threading.CancellationToken, which is neither InvalidCase<T> nor T, because System.Threading.CancellationToken is a type of .NET or of VerificationGlue, not of the project")]
    [Row("public void Rejects(InvalidCase<Secret> invalid)", "has the first parameter 'invalid' of type VerificationGlue.Data.InvalidCase<OrderTests.Secret>, which is neither InvalidCase<T> nor T, because OrderTests.Secret is a type that the generated registration cannot reach")]
    [Row("public void Rejects([Generate] Order order)", "gives its first parameter 'order' a value of its own with [Mock], [Fake<TService>] or [Generate], so it cannot take a case")]
    [Row("public void Rejects()", "has no parameter, and its first parameter must be InvalidCase<T> or T")]
    public async Task An_InvalidData_test_whose_first_parameter_is_neither_InvalidCase_of_T_nor_T_reports_VGT0022(string method, string reason, CancellationToken cancellationToken)
    {
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Data;
            using VerificationGlue.Tests;

            public interface IOrder { }

            public abstract class BaseOrder { public int Total { get; set; } }

            public sealed class Order { public int Total { get; set; } }

            public partial class OrderTests
            {
                private sealed class Secret { public int Total { get; set; } }

                [VerifyTest]
                [InvalidData]
                {{method}} { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics, diagnostic => diagnostic.Id == "VGT0022");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal($"The [InvalidData] on 'Rejects' {reason}, so its rows are not registered", diagnostic.GetMessage());
        Assert.Equal("InvalidData", diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan));
        Assert.Equal("https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/VGT0022.md", diagnostic.Descriptor.HelpLinkUri);
    }

    [VerifyTest]
    [Row("", "[InvalidData(MaxRows = -1)]", "sets MaxRows to -1, which is less than 0")]
    [Row("[assembly: InvalidDataDefaults(MaxRows = -2)]", "[InvalidData]", "takes MaxRows from [assembly: InvalidDataDefaults(MaxRows = -2)], which is less than 0")]
    public async Task A_MaxRows_below_0_reports_VGT0022(string assembly, string attribute, string reason)
    {
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Data;
            using VerificationGlue.Tests;

            {{assembly}}

            public sealed class Order { [System.ComponentModel.DataAnnotations.Range(1, 9)] public int Total { get; set; } }

            public partial class OrderTests
            {
                [VerifyTest]
                {{attribute}}
                public void Rejects(InvalidCase<Order> invalid) { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics, diagnostic => diagnostic.Id == "VGT0022");
        Assert.Equal($"The [InvalidData] on 'Rejects' {reason}, so its rows are not registered", diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("InvalidCase<Order> invalid")]
    [Row("Order order")]
    [Row("Order? order")]
    public async Task An_InvalidData_test_whose_first_parameter_is_InvalidCase_of_T_or_T_reports_nothing(string parameter)
    {
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Data;
            using VerificationGlue.Tests;

            public sealed class Order { [System.ComponentModel.DataAnnotations.Range(1, 9)] public int Total { get; set; } }

            public partial class OrderTests
            {
                [VerifyTest]
                [InvalidData(MaxRows = 3, Inferred = true)]
                public void Rejects({{parameter}}, TestContext context) { }
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public async Task A_row_source_that_is_internal_to_another_assembly_reports_VGT0005()
    {
        var library = Library("""
            namespace Catalog;

            public static class Rows
            {
                internal static System.Collections.Generic.IEnumerable<int> Sizes => new[] { 1 };
            }
            """, "Catalog");

        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                [RowSource("Sizes", MemberType = typeof(Catalog.Rows))]
                public void Totals(int qty) { }
            }
            """, library);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("The [RowSource] on 'Totals' names 'Sizes', which is not a method, property or field of Catalog.Rows, so its rows are not registered", diagnostic.GetMessage());
    }

    [VerifyTest]
    public async Task Row_sources_with_rows_that_match_their_parameters_report_nothing()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public class Rows
            {
                public static IEnumerable<int> Inherited() => [1];
            }

            public class SharedRows : Rows
            {
                public static IEnumerable<(int, long)> Orders => [(1, 2)];
                internal static IEnumerable<int> Above(int min, string label = "") => [min + 1];
                public static IEnumerable<int> Above(string min) => [min.Length];
            }

            public static class StaticRows
            {
                public static IEnumerable<int> Sizes => [1];
            }

            public partial class OrderTests : Rows
            {
                public static (int, long)[] Pairs = [(1, 2)];
                internal static IEnumerable<(short Qty, int Price)> Narrow => [(1, 2)];
                public static async IAsyncEnumerable<(int, long)> Later() { await Task.Yield(); yield return (1, 2); }
                public static IEnumerable<int> Between(long low, decimal high) => [(int)low];

                [VerifyTest]
                [RowSource(nameof(Pairs))]
                [RowSource(nameof(Narrow), DeterministicReplay = true)]
                [RowSource(nameof(Later))]
                [RowSource(nameof(Inherited))]
                [RowSource(nameof(Between), 1, 2)]
                [RowSource(nameof(SharedRows.Orders), MemberType = typeof(SharedRows))]
                [RowSource(nameof(SharedRows.Inherited), MemberType = typeof(SharedRows))]
                [RowSource(nameof(SharedRows.Above), 1, MemberType = typeof(SharedRows))]
                [RowSource(nameof(SharedRows.Above), "a", MemberType = typeof(SharedRows))]
                [RowSource(nameof(SharedRows.Above), 1, null, MemberType = typeof(SharedRows))]
                [RowSource(nameof(StaticRows.Sizes), MemberType = typeof(StaticRows))]
                public void Totals(int qty, long price) { }
            }
            """);

        Assert.Empty(diagnostics);
    }

    /// <summary>
    /// A test whose <c>[RowSource]</c> gives rows of <paramref name="element"/> to <paramref name="parameters"/>.
    /// <paramref name="settings"/> follows the member's name in the attribute.
    /// </summary>
    private static string RowsOf(string element, string parameters, string settings = "") => $$"""
        using System.Reflection;
        using VerificationGlue.Data;
        using VerificationGlue.Tests;

        namespace Shop;

        public sealed class Pet { public string Name { get; init; } = ""; }

        public sealed record Order(int Total);

        public readonly record struct Money(decimal Amount);

        public interface IPet { }

        public enum Level { Low, High }

        public readonly struct OwnCase : IInvalidCase
        {
            public string Path => "Total";
            public VerificationGlue.Data.Rule Rule => default;
            public string Key => "Total:Range";
        }

        public partial class OrderTests
        {
            public static IEnumerable<{{element}}> Cases() => [];

            [VerifyTest]
            [RowSource(nameof(Cases){{settings}})]
            public void Checks({{parameters}}) { }
        }
        """;

    [VerifyTest]
    [Row("Pet", "Pet value", "Shop.Pet")]
    [Row("Order", "object value", "Shop.Order")]
    [Row("Money", "Money value", "Shop.Money")]
    [Row("Money?", "Money? value", "Shop.Money?")]
    [Row("IPet", "IPet value", "Shop.IPet")]
    [Row("(Pet Pet, bool Expected)", "Pet pet, bool expected", "Shop.Pet")]
    [Row("(int Id, Guid Key, Pet Pet)", "int id, Guid key, Pet pet", "System.Guid")]
    [Row("Guid?", "Guid? value", "System.Guid?")]
    [Row("DateTime", "DateTime value", "System.DateTime")]
    [Row("DateTimeOffset", "IComparable value", "System.DateTimeOffset")]
    [Row("Type", "Type value", "System.Type")]
    [Row("int[]", "int[] value", "int[]")]
    [Row("IEnumerable<int>", "IEnumerable<int> value", "System.Collections.Generic.IEnumerable<int>")]
    [Row("(int, int)", "object value", "(int, int)")]
    [Row("ValueTuple<Pet>", "Pet value", "Shop.Pet")]
    [Row("(InvalidCase<Order> Case, int Status)", "InvalidCase<Order> value, int status", "VerificationGlue.Data.InvalidCase<Shop.Order>")]
    [Row("(PairwiseCase<Order> Case, int Status)", "PairwiseCase<Order> value, int status", "VerificationGlue.Data.PairwiseCase<Shop.Order>")]
    public async Task A_row_source_whose_rows_hold_a_value_that_gives_no_test_id_reports_VGT0026(string element, string parameters, string type, CancellationToken cancellationToken)
    {
        var diagnostics = await Analyze(RowsOf(element, parameters));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0026", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(
            $"The [RowSource] on 'Checks' names 'Cases', whose rows hold a value of type {type}. Such a value gives its row no test ID, so the row fails discovery. " +
            "Set DeterministicReplay = true on the [RowSource] when the member returns the same rows in the same order in every process. " +
            "Otherwise replace it with an ITestDataSource attribute that sets TestRow.Key on each row.",
            diagnostic.GetMessage());
        Assert.Equal("RowSource(nameof(Cases))", diagnostic.Location.SourceTree!.GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan));
        Assert.Equal("https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/VGT0026.md", diagnostic.Descriptor.HelpLinkUri);

        Assert.Empty(await Analyze(RowsOf(element, parameters, ", DeterministicReplay = true")));
    }

    [VerifyTest]
    [Row("bool", "bool value")]
    [Row("char", "char value")]
    [Row("sbyte", "sbyte value")]
    [Row("byte", "byte value")]
    [Row("short", "short value")]
    [Row("ushort", "ushort value")]
    [Row("int", "long value")]
    [Row("uint", "uint value")]
    [Row("long", "long value")]
    [Row("ulong", "ulong value")]
    [Row("nint", "nint value")]
    [Row("nuint", "nuint value")]
    [Row("float", "float value")]
    [Row("double", "double value")]
    [Row("decimal", "decimal value")]
    [Row("string?", "string? value")]
    [Row("Level", "Level value")]
    [Row("int?", "int? value")]
    [Row("nint?", "nint? value")]
    [Row("decimal?", "decimal? value")]
    [Row("Level?", "Level? value")]
    [Row("(int Id, string Name, Level? Level)", "int id, string name, Level? level")]
    [Row("object", "object value")]
    [Row("dynamic", "object value")]
    [Row("ValueType", "ValueType value")]
    [Row("Enum", "Enum value")]
    [Row("IComparable", "IComparable value")]
    [Row("IComparable<string>", "IComparable<string> value")]
    [Row("IEquatable<int>", "IEquatable<int> value")]
    [Row("IFormattable", "IFormattable value")]
    [Row("IEnumerable<char>", "IEnumerable<char> value")]
    [Row("System.Collections.IEnumerable", "System.Collections.IEnumerable value")]
    [Row("(int Id, object Value, IComparable Limit)", "int id, object value, IComparable limit")]
    [Row("InvalidCase<Order>", "InvalidCase<Order> value")]
    [Row("PairwiseCase<Order>", "PairwiseCase<Order> value")]
    [Row("IInvalidCase", "IInvalidCase value")]
    [Row("IPairwiseCase", "IPairwiseCase value")]
    [Row("ValueTuple<InvalidCase<Order>>", "InvalidCase<Order> value")]
    [Row("OwnCase", "OwnCase value")]
    [Row("OwnCase?", "OwnCase? value")]
    public async Task A_row_source_whose_rows_may_get_a_test_id_reports_nothing(string element, string parameters)
    {
        var diagnostics = await Analyze(RowsOf(element, parameters));

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public async Task An_async_property_or_field_source_and_each_of_two_sources_report_VGT0026()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public static class SharedCases
            {
                public static IEnumerable<Guid> Keys => [Guid.Empty];
                public static readonly Guid[] More = [Guid.Empty];
                public static async IAsyncEnumerable<Guid> Later(int count) { await Task.Yield(); yield return Guid.Empty; }
            }

            public partial class OrderTests
            {
                [VerifyTest]
                [RowSource(nameof(SharedCases.Keys), MemberType = typeof(SharedCases))]
                [RowSource(nameof(SharedCases.More), MemberType = typeof(SharedCases))]
                [RowSource(nameof(SharedCases.Later), 2, MemberType = typeof(SharedCases))]
                [RowSource(nameof(SharedCases.Keys), MemberType = typeof(SharedCases), DeterministicReplay = true)]
                public void Checks(Guid key) { }
            }
            """);

        Assert.Equal(["VGT0026", "VGT0026", "VGT0026"], diagnostics.Select(diagnostic => diagnostic.Id));
        Assert.Equal(["'Keys'", "'More'", "'Later'"], diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic => diagnostic.GetMessage().Split(' ')[5].TrimEnd(',')));
    }

    [VerifyTest]
    public async Task A_row_source_of_a_generic_base_class_reports_VGT0026_only_for_a_type_argument_that_gives_no_test_id()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public abstract class StoreTests<T>
            {
                public static IEnumerable<T> Cases() => [];

                [VerifyTest]
                [RowSource(nameof(Cases))]
                public void Checks(T value) { }
            }

            public partial class NumberStoreTests : StoreTests<int> { }

            public partial class KeyStoreTests : StoreTests<Guid> { }

            public partial class OtherKeyStoreTests : StoreTests<Guid> { }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0026", diagnostic.Id);
        Assert.Contains("a value of type System.Guid.", diagnostic.GetMessage());
    }

    [VerifyTest]
    public async Task Rows_that_match_their_parameters_report_nothing()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public enum Level { Low, High }

            public partial class OrderTests
            {
                [VerifyTest]
                [Row(2, 10, null, Level.High, 'a', 7)]
                [Row((byte)2, 10L, "note", Level.Low, 'b', null)]
                [Row(2)]
                public void Totals(long qty, double price, string? note, Level level, object letter, int? count) { }
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public async Task Whole_numbers_given_for_decimal_nint_and_nuint_parameters_report_nothing()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                [Row(2, 10)]
                [Row(2, 10UL, 'a', 7, 7U)]
                public void Totals(int qty, decimal price, decimal? tax = null, nint offset = 0, nuint size = 0) { }
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    [Row("[Row(2.5)]", "decimal", "gives 2.5 (double) for the parameter 'value' of type decimal")]
    [Row("[Row(2L)]", "nint", "gives 2 (long) for the parameter 'value' of type nint")]
    [Row("[Row(-1)]", "nuint", "gives -1 (int) for the parameter 'value' of type nuint")]
    public async Task A_value_with_no_implicit_conversion_to_decimal_nint_or_nuint_reports_VGT0002(string row, string type, string reason)
    {
        var diagnostics = await Analyze($$"""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                [VerifyTest]
                {{row}}
                public void Totals({{type}} value) { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0002", diagnostic.Id);
        Assert.Equal($"The [Row] on 'Totals' {reason}, so the row is not registered", diagnostic.GetMessage());
    }

    [VerifyTest]
    public async Task A_row_value_the_registration_cannot_write_reports_VGT0002_and_not_VGT0006()
    {
        var diagnostics = await Analyze("""
            using VerificationGlue.Tests;

            public partial class OrderTests
            {
                private sealed class Secret { }

                [VerifyTest]
                [Row(typeof(Secret))]
                public void Totals(Type type) { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0002", diagnostic.Id);
        Assert.Equal("The [Row] on 'Totals' gives typeof(OrderTests.Secret), which the generated registration cannot write, so the row is not registered", diagnostic.GetMessage());
    }

    private const string Usings = """
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;

        """;

    private const string Bootstraps = """
        public interface IClock { DateTime Now { get; } }

        public sealed class PlainBootstrap : ITestContainerBootstrap
        {
            public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => throw new NotImplementedException();
        }

        public sealed class ChildBootstrap : ITestContainerBootstrap, ISupportsChildOverrides
        {
            public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => throw new NotImplementedException();
        }

        public sealed class PlainContainerAttribute : ContainerAttribute<PlainBootstrap>;

        """;

    [VerifyTest]
    [Row("", "[Container<PlainBootstrap>(Scope = ContainerScope.Class)]", "", "public void M([Mock] IClock clock) { }", "Class")]
    [Row("[assembly: Container<PlainBootstrap>(Scope = ContainerScope.Assembly)]", "", "", "public void M([Mock] IClock clock) { }", "Assembly")]
    [Row("", "", "[Container<PlainBootstrap>(Scope = ContainerScope.Class)]", "public void M([Mock] IClock clock) { }", "Class")]
    [Row("", "[Container<ChildBootstrap>(Scope = ContainerScope.Class)]", "[Container<PlainBootstrap>(Scope = ContainerScope.Assembly)]", "public void M([Mock] IClock clock) { }", "Assembly")]
    [Row("", "[PlainContainer(Scope = ContainerScope.Class)]", "", "public void M([Mock] IClock clock) { }", "Class")]
    [Row("", "[Container<PlainBootstrap>(Scope = ContainerScope.Class)]", "", "public void M() { } public OrderTests([Mock] IClock clock) { }", "Class")]
    public async Task A_mock_under_a_shared_container_without_child_overrides_reports_VGT0008(
        string assembly, string type, string method, string members, string scope)
    {
        var diagnostics = await Analyze($$"""
            {{Usings}}
            {{assembly}}
            {{Bootstraps}}
            {{type}}
            public partial class OrderTests
            {
                {{method}}
                [VerifyTest]
                {{members}}
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0008", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(
            $"The test 'M' has [Mock] parameters, but its container PlainBootstrap is shared with Scope = {scope} and PlainBootstrap does not implement ISupportsChildOverrides, so the system under test would not receive the mocks",
            diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("[Container<PlainBootstrap>]", "public void M([Mock] IClock clock) { }")]
    [Row("[Container<PlainBootstrap>(Scope = ContainerScope.Test)]", "public void M([Mock] IClock clock) { }")]
    [Row("[Container<ChildBootstrap>(Scope = ContainerScope.Class)]", "public void M([Mock] IClock clock) { }")]
    [Row("[Container<PlainBootstrap>(Scope = ContainerScope.Assembly)]", "public void M(IClock clock) { }")]
    [Row("[Container<PlainBootstrap>(Scope = ContainerScope.Class)]", "public static void M() { } public OrderTests([Mock] IClock clock) { }")]
    [Row("[Container<PlainBootstrap>]", "public void M([Fake<IClock>] FixedClock clock) { }")]
    [Row("[Container<ChildBootstrap>(Scope = ContainerScope.Class)]", "public void M([Fake<IClock>] FixedClock clock) { }")]
    public async Task A_container_that_returns_the_mocks_reports_nothing(string type, string members)
    {
        var diagnostics = await Analyze($$"""
            {{Usings}}
            {{Bootstraps}}
            {{FixedClock}}
            {{type}}
            public partial class OrderTests
            {
                [VerifyTest]
                {{members}}
            }
            """);

        Assert.Empty(diagnostics);
    }

    private const string FixedClock = """
        public sealed class FixedClock : IClock
        {
            public DateTime Now { get; set; }
        }

        """;

    [VerifyTest]
    [Row("Class", "public void M([Fake<IClock>] FixedClock clock) { }", "[Fake<TService>]", "fakes")]
    [Row("Assembly", "public void M() { } public OrderTests([Fake<IClock>] FixedClock clock) { }", "[Fake<TService>]", "fakes")]
    [Row("Class", "public void M([Mock] IFormatProvider provider, [Fake<IClock>] FixedClock clock) { }", "[Mock] and [Fake<TService>]", "mocks and fakes")]
    public async Task A_fake_under_a_shared_container_without_child_overrides_reports_VGT0008(string scope, string members, string parameters, string instances)
    {
        var diagnostics = await Analyze($$"""
            {{Usings}}
            {{Bootstraps}}
            {{FixedClock}}
            [Container<PlainBootstrap>(Scope = ContainerScope.{{scope}})]
            public partial class OrderTests
            {
                [VerifyTest]
                {{members}}
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0008", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(
            $"The test 'M' has {parameters} parameters, but its container PlainBootstrap is shared with Scope = {scope} and PlainBootstrap does not implement ISupportsChildOverrides, so the system under test would not receive the {instances}",
            diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("[Fake<IClock>] IClock clock", "IClock is not a concrete class. The runner creates the fake with new(), so the parameter's type is the fake's class. Use [Mock] for an interface or an abstract class")]
    [Row("[Fake<IClock>] AbstractClock clock", "AbstractClock is not a concrete class. The runner creates the fake with new(), so the parameter's type is the fake's class. Use [Mock] for an interface or an abstract class")]
    [Row("[Fake<IClock>] NeedsTime clock", "NeedsTime has no accessible constructor that takes no arguments")]
    [Row("[Fake<IClock>] HiddenClock clock", "HiddenClock has no accessible constructor that takes no arguments")]
    [Row("[Fake<IClock>] RequiredClock clock", "RequiredClock has a required member that its constructor does not set")]
    [Row("[Fake<IClock>] Unrelated clock", "Unrelated does not derive from or implement IClock, so the container could not return it for IClock")]
    [Row("[Fake<IClock>][Mock] FixedClock clock", "the parameter also has [Mock]. Keep [Mock] for a generated mock, or [Fake<T>] for a class of your own")]
    public async Task A_fake_the_runner_cannot_create_reports_VGT0016(string parameter, string reason)
    {
        var diagnostics = await Analyze($$"""
            {{Usings}}
            {{Bootstraps}}
            {{FixedClock}}
            public abstract class AbstractClock : IClock { public DateTime Now => default; }
            public sealed class NeedsTime(DateTime now) : IClock { public DateTime Now => now; }
            public sealed class HiddenClock : IClock { private HiddenClock() { } public DateTime Now => default; }
            public sealed class RequiredClock : IClock { public required DateTime Now { get; init; } }
            public sealed class Unrelated;

            public partial class OrderTests
            {
                [VerifyTest]
                public void M({{parameter}}) { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0016", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal($"The runner cannot create the [Fake<IClock>] parameter 'clock' of 'OrderTests.M({parameter.Split(' ')[^2]})', because {reason}", diagnostic.GetMessage());
        Assert.StartsWith("Fake<IClock>", diagnostic.Location.SourceTree!.ToString()[diagnostic.Location.SourceSpan.Start..]);
    }

    [VerifyTest]
    [Row("public sealed class DefaultedClock(int offset = 0) : IClock { public DateTime Now => default; }", "DefaultedClock")]
    [Row("public class BaseClock : IClock { public DateTime Now => default; } public sealed class DerivedClock : BaseClock;", "DerivedClock")]
    public async Task A_fake_with_a_constructor_that_takes_no_arguments_reports_nothing(string declaration, string type)
    {
        var diagnostics = await Analyze($$"""
            {{Usings}}
            {{Bootstraps}}
            {{declaration}}

            public partial class OrderTests
            {
                [VerifyTest]
                public void M([Fake<IClock>] {{type}} clock) { }
            }
            """);

        Assert.Empty(diagnostics);
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string source, params MetadataReference[] references)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)], references);
        var analyzed = compilation.WithAnalyzers([new TestAnalyzer()]);
        return await analyzed.GetAnalyzerDiagnosticsAsync(CancellationToken.None);
    }

    private static PortableExecutableReference Library(string source, string name)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        Assert.True(compilation.Emit(stream).Success);
        return MetadataReference.CreateFromImage(stream.ToArray());
    }
}
