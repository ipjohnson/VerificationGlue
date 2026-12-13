using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Generators.Testing;
using VerificationGlue.Migrate.CodeFixes;
using VerificationGlue.Tests.Generator;

namespace VerificationGlue.Migrate.Specs;

/// <summary>
/// TestAttributeCodeFix writes the xunit attributes of a method that VGT0023 reports as VerificationGlue.Tests attributes.
/// The xunit types are stubs with xunit's names and properties, in a file of their own. NUnitAttributeMapSpecs cover NUnit,
/// and TUnitAttributeMapSpecs cover TUnit.
/// </summary>
public class TestAttributeCodeFixSpecs
{
    [VerifyTest]
    public async Task Fix_all_writes_Fact_and_Theory_tests_as_VerifyTest_tests_and_leaves_a_MemberData_test(CancellationToken cancellationToken)
    {
        const string before = """
            using System.Collections.Generic;
            using Xunit;

            namespace Shop;

            public class CheckoutTests
            {
                public static TheoryData<int> Quantities => new() { 1, 2 };

                /// <summary>Two items at 10 cost 20.</summary>
                [Fact]
                public void Total_multiplies_quantity_and_price()
                {
                    Assert.Equal(20, 2 * 10);
                }

                [Theory]
                [InlineData(2, 10, 20)]
                [InlineData(3, 5, 15, Skip = "Prices change on Monday")]
                public void Totals(int qty, int price, int expected)
                {
                    Assert.Equal(expected, qty * price);
                }

                [Fact(Skip = "The sandbox is down")]
                public void Refunds() => Assert.True(true);

                [Theory]
                [MemberData(nameof(Quantities))]
                public void Counts(int qty) => Assert.True(qty > 0);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using System.Collections.Generic;
            using VerificationGlue.Tests;
            using Xunit;

            namespace Shop;

            public class CheckoutTests
            {
                public static TheoryData<int> Quantities => new() { 1, 2 };

                /// <summary>Two items at 10 cost 20.</summary>
                [VerifyTest]
                public void Total_multiplies_quantity_and_price()
                {
                    Assert.Equal(20, 2 * 10);
                }

                [VerifyTest]
                [Row(2, 10, 20)]
                [Row(3, 5, 15, Skip = "Prices change on Monday")]
                public void Totals(int qty, int price, int expected)
                {
                    Assert.Equal(expected, qty * price);
                }

                [VerifyTest]
                [Skip("The sandbox is down")]
                public void Refunds() => Assert.True(true);

                [Theory]
                [MemberData(nameof(Quantities))]
                public void Counts(int qty) => Assert.True(qty > 0);
            }
            """,
            fixedSource);
        var remaining = Assert.Single(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
        Assert.Equal("VGT0023", remaining.Id);
        Assert.Equal("Counts", remaining.Location.SourceTree!.GetText(cancellationToken).ToString(remaining.Location.SourceSpan));
    }

    [VerifyTest]
    [Row("[Fact]", "[VerifyTest]")]
    [Row("[Fact()]", "[VerifyTest]")]
    [Row("[Xunit.Fact]", "[VerifyTest]")]
    [Row("[FactAttribute]", "[VerifyTest]")]
    [Row("[Fact(Skip = \"slow\")]", "[VerifyTest]\n[Skip(\"slow\")]")]
    [Row("[Fact(Skip = null)]", "[VerifyTest]")]
    [Row("[Fact(Explicit = true)]", "[VerifyTest]\n[Explicit]")]
    [Row("[Fact(Explicit = false)]", "[VerifyTest]")]
    [Row("[Fact(Timeout = 2000)]", "[VerifyTest]\n[TimeLimit(2000)]")]
    [Row("[Fact(Timeout = 0)]", "[VerifyTest]")]
    [Row("[Fact(Skip = \"slow\", Explicit = true, Timeout = 500)]", "[VerifyTest]\n[Skip(\"slow\")]\n[Explicit]\n[TimeLimit(500)]")]
    [Row("[Fact]\n[Trait(\"Speed\", \"Fast\")]", "[VerifyTest]\n[Trait(\"Speed\", \"Fast\")]")]
    [Row("[Fact]\n[Xunit.Trait(\"Speed\", \"Fast\")]", "[VerifyTest]\n[Trait(\"Speed\", \"Fast\")]")]
    [Row("[Fact]\n[Obsolete(\"Use the new total\")]", "[VerifyTest]\n[Obsolete(\"Use the new total\")]")]
    [Row("[Fact] [Trait(\"Speed\", \"Fast\")]", "[VerifyTest] [Trait(\"Speed\", \"Fast\")]")]
    [Row("[Fact]\n[Trait(\"Category\", \"Slow\")]", "[VerifyTest]\n[Category(\"Slow\")]")]
    [Row("[Fact]\n[Trait(OrderTests.CategoryName, OrderTests.Speed)]", "[VerifyTest]\n[Category(OrderTests.Speed)]")]
    [Row("[Fact, Trait(\"Category\", \"Slow\"), Trait(\"Area\", \"Pay\")]", "[VerifyTest, Category(\"Slow\"), Trait(\"Area\", \"Pay\")]")]
    [Row("[Fact]\n[Trait(\"category\", \"Slow\")]", "[VerifyTest]\n[Trait(\"category\", \"Slow\")]")]
    [Row("[Fact]\n[Trait(value: \"Slow\", name: \"Category\")]", "[VerifyTest]\n[Trait(value: \"Slow\", name: \"Category\")]")]
    [Row("[Theory]\n[InlineData(1)]\n[InlineData(2)]", "[VerifyTest]\n[Row(1)]\n[Row(2)]")]
    [Row("[Theory]\n[InlineData(data: 1)]", "[VerifyTest]\n[Row(1)]")]
    [Row("[Theory, InlineData(1), InlineData(2)]", "[VerifyTest, Row(1), Row(2)]")]
    [Row("[Theory]\n[InlineData(1, Skip = \"flaky\")]", "[VerifyTest]\n[Row(1, Skip = \"flaky\")]")]
    [Row("[Theory]\n[InlineData(1, TestDisplayName = \"one\")]", "[VerifyTest]\n[Row(1, DisplayName = \"one\")]")]
    [Row("[Theory]\n[InlineData(1, Traits = [\"Speed\", \"Fast\", \"Area\", \"Pay\"])]", "[VerifyTest]\n[Row(1, Traits = new[] { \"Speed=Fast\", \"Area=Pay\" })]")]
    [Row("[Theory]\n[InlineData(1, Traits = new[] { \"Speed\", \"Fast\" })]", "[VerifyTest]\n[Row(1, Traits = new[] { \"Speed=Fast\" })]")]
    [Row("[Theory]\n[InlineData(1, Traits = new string[] { OrderTests.Speed, \"Fast\" })]", "[VerifyTest]\n[Row(1, Traits = new[] { \"Speed=Fast\" })]")]
    [Row("[Theory]\n[InlineData(1, Traits = [])]", "[VerifyTest]\n[Row(1)]")]
    [Row("[Theory]\n[InlineData(1, Traits = [\"Category\", \"A\"])]", "[VerifyTest]\n[Row(1, Categories = [\"A\"])]")]
    [Row("[Theory]\n[InlineData(1, Traits = [\"Category\", \"A\", \"Speed\", \"Fast\", \"Category\", \"B\"])]", "[VerifyTest]\n[Row(1, Traits = new[] { \"Speed=Fast\" }, Categories = [\"A\", \"B\"])]")]
    [Row("[Theory]\n[InlineData(1, Traits = [\"Category\", \"A\"], Skip = \"flaky\")]", "[VerifyTest]\n[Row(1, Categories = [\"A\"], Skip = \"flaky\")]")]
    [Row("[Theory(Skip = \"later\")]\n[InlineData(1)]", "[VerifyTest]\n[Skip(\"later\")]\n[Row(1)]")]
    [Row("[Theory(Explicit = true, Timeout = 100)]\n[InlineData(1)]", "[VerifyTest]\n[Explicit]\n[TimeLimit(100)]\n[Row(1)]")]
    public async Task The_fix_writes_the_attributes_of_one_test(string attributes, string expected, CancellationToken cancellationToken)
    {
        var fixedSource = await AttributeFix.Fix(Test(attributes), cancellationToken);

        Assert.Equal(Fixed(expected), fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    [Row("[Theory]\n[MemberData(nameof(OrderTests.Values))]")]
    [Row("[Theory]\n[InlineData(1)]\n[MemberData(nameof(OrderTests.Values))]")]
    [Row("[Theory]")]
    [Row("[Fact]\n[InlineData(1)]")]
    [Row("[Fact(DisplayName = \"Totals one order\")]")]
    [Row("[Fact(Skip = \"slow\", SkipWhen = nameof(OrderTests.Ci))]")]
    [Row("[Fact(Skip = \"slow\", SkipUnless = nameof(OrderTests.Ci), SkipType = typeof(OrderTests))]")]
    [Row("[Theory(DisableDiscoveryEnumeration = true)]\n[InlineData(1)]")]
    [Row("[Theory]\n[InlineData(1, Explicit = true)]")]
    [Row("[Theory]\n[InlineData(1, Timeout = 100)]")]
    [Row("[Theory]\n[InlineData(1, Label = \"one\")]")]
    [Row("[Theory]\n[InlineData(1, Traits = [\"Speed\"])]")]
    [Row("[Theory]\n[InlineData(1, Traits = [\"Speed\", null])]")]
    [Row("[SlowFact]")]
    [Row("[Fact]\n[Fast]")]
    public async Task A_test_with_an_attribute_the_map_cannot_rewrite_gets_no_fix(string attributes, CancellationToken cancellationToken)
    {
        var source = Test(attributes);
        var document = AttributeFix.Document(source);
        var diagnostic = Assert.Single(await AttributeFix.Diagnostics(document, cancellationToken));

        Assert.Empty(await AttributeFix.Actions(document, diagnostic, cancellationToken));
        Assert.Equal(source, await AttributeFix.FixAll(source, cancellationToken));
    }

    [VerifyTest]
    public async Task The_fix_of_one_test_keeps_using_Xunit_for_another_test(CancellationToken cancellationToken)
    {
        const string before = """
            using Xunit;

            public class OrderTests
            {
                [Fact]
                public void Totals() { }

                [Fact]
                public void Ships() { }
            }
            """;

        var document = AttributeFix.Document(before);
        var diagnostics = await AttributeFix.Diagnostics(document, cancellationToken);
        var fixedSource = await AttributeFix.Apply(document, diagnostics.Single(diagnostic => diagnostic.GetMessage().StartsWith("'Totals'", StringComparison.Ordinal)), cancellationToken);

        Assert.Equal(
            """
            using VerificationGlue.Tests;
            using Xunit;

            public class OrderTests
            {
                [VerifyTest]
                public void Totals() { }

                [Fact]
                public void Ships() { }
            }
            """,
            fixedSource);
    }

    [VerifyTest]
    public async Task The_fix_replaces_using_Xunit_when_only_a_Trait_of_the_class_binds_to_it(CancellationToken cancellationToken)
    {
        const string before = """
            // Checkout tests.
            using Xunit;

            [Trait("Area", "Pay")]
            public class OrderTests
            {
                [Fact]
                public void Totals() { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            // Checkout tests.
            using VerificationGlue.Tests;

            [Trait("Area", "Pay")]
            public class OrderTests
            {
                [VerifyTest]
                public void Totals() { }
            }
            """,
            fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    public async Task The_fix_writes_a_Category_trait_of_the_class_as_Category(CancellationToken cancellationToken)
    {
        const string before = """
            using Xunit;

            [Trait("Category", "Pay")]
            [Trait("Area", "Checkout")]
            public class OrderTests
            {
                [Fact]
                public void Totals() => Assert.True(true);

                [Theory]
                [InlineData(1, Traits = ["Category", "Slow"])]
                public void Counts(int value) => Assert.True(value > 0);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using VerificationGlue.Tests;
            using Xunit;

            [Category("Pay")]
            [VerificationGlue.Tests.Trait("Area", "Checkout")]
            public class OrderTests
            {
                [VerifyTest]
                public void Totals() => Assert.True(true);

                [VerifyTest]
                [Row(1, Categories = ["Slow"])]
                public void Counts(int value) => Assert.True(value > 0);
            }
            """,
            fixedSource);
        var document = AttributeFix.Document(fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(document, cancellationToken));
        Assert.Empty(await AttributeFix.TestDiagnostics(document, cancellationToken));
    }

    [VerifyTest]
    public async Task The_fix_adds_no_using_that_a_global_using_gives(CancellationToken cancellationToken)
    {
        const string before = """
            using System;
            using Xunit;

            public class OrderTests
            {
                [Fact]
                public void Totals() { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken, globalUsings: "global using VerificationGlue.Tests;\n");

        Assert.Equal(
            """
            using System;

            public class OrderTests
            {
                [VerifyTest]
                public void Totals() { }
            }
            """,
            fixedSource);
    }

    [VerifyTest]
    public async Task The_fix_keeps_using_Xunit_for_an_extension_method_of_xunit(CancellationToken cancellationToken)
    {
        const string before = """
            using Xunit;

            public class OrderTests
            {
                [Fact]
                public void Totals() => 3.Check();
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using VerificationGlue.Tests;
            using Xunit;

            public class OrderTests
            {
                [VerifyTest]
                public void Totals() => 3.Check();
            }
            """,
            fixedSource);
    }

    [VerifyTest]
    public async Task The_fix_writes_Trait_in_full_when_the_file_keeps_using_Xunit(CancellationToken cancellationToken)
    {
        const string before = """
            using Xunit;

            public class OrderTests
            {
                [Fact]
                [Trait("Speed", "Fast")]
                public void Totals() => Assert.True(true);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using VerificationGlue.Tests;
            using Xunit;

            public class OrderTests
            {
                [VerifyTest]
                [VerificationGlue.Tests.Trait("Speed", "Fast")]
                public void Totals() => Assert.True(true);
            }
            """,
            fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    public async Task The_fix_writes_a_Trait_of_the_class_as_the_VerificationGlue_Trait_when_the_file_keeps_using_Xunit(CancellationToken cancellationToken)
    {
        const string before = """
            using Xunit;

            [Trait("Area", "Pay")]
            public class OrderTests
            {
                [Fact]
                public void Totals() => Assert.True(true);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using VerificationGlue.Tests;
            using Xunit;

            [VerificationGlue.Tests.Trait("Area", "Pay")]
            public class OrderTests
            {
                [VerifyTest]
                public void Totals() => Assert.True(true);
            }
            """,
            fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    public void The_fix_fixes_VGT0023_with_Fix_all()
    {
        var fix = new TestAttributeCodeFix();

        Assert.Equal(["VGT0023"], fix.FixableDiagnosticIds);
        Assert.NotNull(fix.GetFixAllProvider());
    }

    private static string Test(string attributes) => $$"""
        using System;
        using Xunit;

        namespace Shop;

        public class OrderTests
        {
            public const string Speed = "Speed";

            public const string CategoryName = "Category";

            public static bool Ci => false;

            public static Xunit.TheoryData<int> Values => new() { 1 };

            {{attributes.Replace("\n", "\n    ")}}
            public void Totals(int value)
            {
            }
        }
        """;

    private static string Fixed(string attributes) =>
        Test(attributes).Replace("using System;\nusing Xunit;\n", "using System;\nusing VerificationGlue.Tests;\n");
}

internal static class AttributeFix
{
    private const string Stubs = """
        #nullable enable
        namespace Xunit
        {
            public class FactAttribute : System.Attribute
            {
                public string? DisplayName { get; set; }
                public bool Explicit { get; set; }
                public string? Skip { get; set; }
                public System.Type? SkipType { get; set; }
                public string? SkipUnless { get; set; }
                public string? SkipWhen { get; set; }
                public int Timeout { get; set; }
            }

            public class TheoryAttribute : FactAttribute
            {
                public bool DisableDiscoveryEnumeration { get; set; }
            }

            [System.AttributeUsage(System.AttributeTargets.Method, AllowMultiple = true)]
            public sealed class InlineDataAttribute : Xunit.v3.DataAttribute
            {
                public InlineDataAttribute(params object?[]? data) { }
            }

            [System.AttributeUsage(System.AttributeTargets.Method, AllowMultiple = true)]
            public sealed class MemberDataAttribute : Xunit.v3.DataAttribute
            {
                public MemberDataAttribute(string memberName, params object?[]? arguments) { }
            }

            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method, AllowMultiple = true)]
            public sealed class TraitAttribute : System.Attribute
            {
                public TraitAttribute(string name, string value) { }
            }

            public class TheoryData<T> : System.Collections.Generic.List<T> { }

            public static class Assert
            {
                public static void Equal<T>(T expected, T actual) { }
                public static void True(bool condition) { }
            }

            public static class CheckExtensions
            {
                public static void Check(this int value) { }
            }
        }

        namespace Xunit.v3
        {
            public abstract class DataAttribute : System.Attribute
            {
                public bool Explicit { get; set; }
                public string? Label { get; set; }
                public string? Skip { get; set; }
                public string? TestDisplayName { get; set; }
                public int Timeout { get; set; }
                public string[]? Traits { get; set; }
            }

            public interface ITraitAttribute { }
        }

        namespace NUnit.Framework
        {
            using System;

            [AttributeUsage(AttributeTargets.Method)]
            public class TestAttribute : Attribute
            {
                public string? Author { get; set; }
                public string? Description { get; set; }
                public object? ExpectedResult { get; set; }
                public Type? TestOf { get; set; }
            }

            [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
            public class TestCaseAttribute : Attribute
            {
                public TestCaseAttribute(params object?[]? arguments) { }
                public TestCaseAttribute(object? arg) { }
                public TestCaseAttribute(object? arg1, object? arg2) { }
                public TestCaseAttribute(object? arg1, object? arg2, object? arg3) { }
                public string? Author { get; set; }
                public string? Category { get; set; }
                public string? Description { get; set; }
                public string? ExcludePlatform { get; set; }
                public object? ExpectedResult { get; set; }
                public bool Explicit { get; set; }
                public string? Ignore { get; set; }
                public string? IgnoreReason { get; set; }
                public string? IncludePlatform { get; set; }
                public string? Reason { get; set; }
                public string? TestName { get; set; }
                public Type? TestOf { get; set; }
                public Type[]? TypeArgs { get; set; }
                public string? Until { get; set; }
            }

            [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
            public class TestCaseSourceAttribute(string sourceName) : Attribute { }

            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            public class TestFixtureAttribute : Attribute
            {
                public TestFixtureAttribute() { }
                public TestFixtureAttribute(params object?[]? arguments) { }
                public string? Category { get; set; }
                public string? Description { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public class IgnoreAttribute(string reason) : Attribute
            {
                public string? Until { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public class ExplicitAttribute : Attribute
            {
                public ExplicitAttribute() { }
                public ExplicitAttribute(string reason) { }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
            public class CategoryAttribute(string name) : Attribute { }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public class TimeoutAttribute(int timeout) : Attribute { }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public class CancelAfterAttribute(int timeout) : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public class RepeatAttribute : Attribute
            {
                public RepeatAttribute(int count) { }
                public RepeatAttribute(int count, bool stopOnFailure) { }
                public bool StopOnFailure { get; set; }
            }

            [AttributeUsage(AttributeTargets.Method)]
            public class RetryAttribute(int tryCount) : Attribute
            {
                public Type[]? RetryExceptions { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public class CultureAttribute(string cultures) : Attribute { }

            [AttributeUsage(AttributeTargets.Parameter)]
            public class ValuesAttribute : Attribute
            {
                public ValuesAttribute() { }
                public ValuesAttribute(object? arg1) { }
                public ValuesAttribute(object? arg1, object? arg2) { }
                public ValuesAttribute(object? arg1, object? arg2, object? arg3) { }
                public ValuesAttribute(params object?[]? args) { }
            }

            [AttributeUsage(AttributeTargets.Parameter)]
            public class RangeAttribute(int from, int to) : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public class SequentialAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
            public class ParallelizableAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
            public sealed class NonParallelizableAttribute : ParallelizableAttribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public class SetUpAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public class TearDownAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public class OneTimeSetUpAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public class OneTimeTearDownAttribute : Attribute { }

            public static class Assert
            {
                public static void That(bool condition) { }
                public static void AreEqual(object? expected, object? actual) { }
                public static void Ignore(string message) { }
            }
        }

        namespace Shop
        {
            public sealed class SlowFactAttribute : Xunit.FactAttribute { }

            public sealed class FastAttribute : System.Attribute, Xunit.v3.ITraitAttribute { }

            public sealed class SlowTestAttribute : NUnit.Framework.TestAttribute { }
        }
        """;

    private static IReadOnlyList<MetadataReference> References { get; } =
        [.. MigrateHarness.References, MetadataReference.CreateFromFile(typeof(VerifyTestAttribute).Assembly.Location)];

    public static async Task<string> Fix(string source, CancellationToken cancellationToken)
    {
        var document = Document(source);
        return await Apply(document, Assert.Single(await Diagnostics(document, cancellationToken)), cancellationToken);
    }

    public static async Task<string> Apply(Document document, Diagnostic diagnostic, CancellationToken cancellationToken)
    {
        var operations = await Assert.Single(await Actions(document, diagnostic, cancellationToken)).GetOperationsAsync(cancellationToken);
        var solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        return (await solution.GetDocument(document.Id)!.GetTextAsync(cancellationToken)).ToString();
    }

    public static async Task<IReadOnlyList<CodeAction>> Actions(Document document, Diagnostic diagnostic, CancellationToken cancellationToken)
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await new TestAttributeCodeFix().RegisterCodeFixesAsync(context);
        return actions;
    }

    public static async Task<string> FixAll(string source, CancellationToken cancellationToken, string? globalUsings = null)
    {
        var document = Document(source, globalUsings);
        var diagnostics = await Diagnostics(document, cancellationToken);
        Assert.NotEmpty(diagnostics);
        var fix = new TestAttributeCodeFix();
        var context = new FixAllContext(
            document,
            fix,
            FixAllScope.Document,
            TestAttributeCodeFix.Title,
            ["VGT0023"],
            new DiagnosticProvider(diagnostics),
            cancellationToken);

        var action = await fix.GetFixAllProvider().GetFixAsync(context);
        var operations = await action!.GetOperationsAsync(cancellationToken);
        var solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        return (await solution.GetDocument(document.Id)!.GetTextAsync(cancellationToken)).ToString();
    }

    /// <summary>The VGT0023 diagnostics of the document's project, after checking that it compiles.</summary>
    public static async Task<ImmutableArray<Diagnostic>> Diagnostics(Document document, CancellationToken cancellationToken)
    {
        var compilation = (await document.Project.GetCompilationAsync(cancellationToken))!;
        Assert.Empty(compilation.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()));
        return await compilation.WithAnalyzers([new OtherFrameworkAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);
    }

    /// <summary>The diagnostics of VerificationGlue.Tests' TestAnalyzer for the document's project, such as VGT0002 for a row that does not match.</summary>
    public static async Task<ImmutableArray<Diagnostic>> TestDiagnostics(Document document, CancellationToken cancellationToken)
    {
        var compilation = (await document.Project.GetCompilationAsync(cancellationToken))!;
        return await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);
    }

    /// <summary>The sources that VerificationGlue.Tests' TestGenerator writes for the source, after checking that it reports no error.</summary>
    public static async Task<string> Generated(string source, CancellationToken cancellationToken, string? globalUsings = null)
    {
        var compilation = (await Document(source, globalUsings).Project.GetCompilationAsync(cancellationToken))!;
        var driver = CSharpGeneratorDriver.Create([new TestGenerator().AsSourceGenerator()], parseOptions: MigrateHarness.ParseOptions);
        var result = driver.RunGenerators(compilation, cancellationToken).GetRunResult();
        Assert.Empty(result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()));
        return string.Concat(result.GeneratedTrees.Select(tree => tree.GetText(cancellationToken).ToString()));
    }

    public static Document Document(string source, string? globalUsings = null)
    {
        var workspace = new AdhocWorkspace();
        var project = workspace.AddProject(ProjectInfo.Create(
            ProjectId.CreateNewId(),
            VersionStamp.Default,
            "Fix",
            "Fix",
            LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable),
            parseOptions: MigrateHarness.ParseOptions,
            metadataReferences: References));
        project = workspace.AddDocument(project.Id, "Stubs.cs", Microsoft.CodeAnalysis.Text.SourceText.From(Stubs)).Project;
        project = workspace.AddDocument(project.Id, "MSTest.cs", Microsoft.CodeAnalysis.Text.SourceText.From(MSTestStubs.Source)).Project;
        project = workspace.AddDocument(project.Id, "TUnit.cs", Microsoft.CodeAnalysis.Text.SourceText.From(TUnitStubs.Source)).Project;
        if (globalUsings is not null)
        {
            project = workspace.AddDocument(project.Id, "GlobalUsings.cs", Microsoft.CodeAnalysis.Text.SourceText.From(globalUsings)).Project;
        }

        return workspace.AddDocument(project.Id, "Tests.cs", Microsoft.CodeAnalysis.Text.SourceText.From(source));
    }

    private sealed class DiagnosticProvider(ImmutableArray<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
    {
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>([]);
    }
}
