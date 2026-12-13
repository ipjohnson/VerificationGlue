namespace VerificationGlue.Migrate.Specs;

/// <summary>
/// TestAttributeCodeFix writes the NUnit attributes of a method that VGT0023 reports as VerificationGlue.Tests attributes.
/// The NUnit types are stubs with NUnit's names, constructors and properties, in the file of AttributeFix.
/// </summary>
public class NUnitAttributeMapSpecs
{
    [VerifyTest]
    public async Task Fix_all_writes_an_NUnit_fixture_and_keeps_using_NUnit_Framework_for_Assert(CancellationToken cancellationToken)
    {
        const string before = """
            using NUnit.Framework;

            namespace Shop;

            /// <summary>Checkout totals.</summary>
            [TestFixture]
            public class CheckoutTests
            {
                public static int[] Quantities => new[] { 1, 2 };

                [Test]
                public void Total_multiplies_quantity_and_price() => Assert.AreEqual(20, 2 * 10);

                [TestCase(2, 10, 20)]
                [TestCase(3, 5, 15, Ignore = "Prices change on Monday", Category = "Pay")]
                public void Totals(int qty, int price, int expected) => Assert.AreEqual(expected, qty * price);

                [Test, Explicit]
                public void Prints_a_receipt() => Assert.That(true);

                [Test]
                [Repeat(3)]
                public void Rounds([Values(1, 2)] int qty, [Values] bool member) => Assert.That(qty > 0);

                [TestCaseSource(nameof(Quantities))]
                public void Counts(int qty) => Assert.That(qty > 0);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using NUnit.Framework;
            using VerificationGlue.Tests;

            namespace Shop;

            /// <summary>Checkout totals.</summary>
            public class CheckoutTests
            {
                public static int[] Quantities => new[] { 1, 2 };

                [VerifyTest]
                public void Total_multiplies_quantity_and_price() => Assert.AreEqual(20, 2 * 10);

                [VerifyTest]
                [Row(2, 10, 20)]
                [Row(3, 5, 15, Skip = "Prices change on Monday", Categories = ["Pay"])]
                public void Totals(int qty, int price, int expected) => Assert.AreEqual(expected, qty * price);

                [VerifyTest, VerificationGlue.Tests.Explicit]
                public void Prints_a_receipt() => Assert.That(true);

                [VerifyTest]
                [VerificationGlue.Tests.Repeat(3)]
                public void Rounds([VerificationGlue.Tests.Values(1, 2)] int qty, [VerificationGlue.Tests.Values] bool member) => Assert.That(qty > 0);

                [TestCaseSource(nameof(Quantities))]
                public void Counts(int qty) => Assert.That(qty > 0);
            }
            """,
            fixedSource);
        var remaining = Assert.Single(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
        Assert.Equal("Counts", remaining.Location.SourceTree!.GetText(cancellationToken).ToString(remaining.Location.SourceSpan));
    }

    [VerifyTest]
    [Row("[Test]", "", "[VerifyTest]")]
    [Row("[Test()]", "", "[VerifyTest]")]
    [Row("[NUnit.Framework.Test]", "", "[VerifyTest]")]
    [Row("[TestAttribute]", "", "[VerifyTest]")]
    [Row("[Test]\n[Obsolete(\"Use the new total\")]", "", "[VerifyTest]\n[Obsolete(\"Use the new total\")]")]
    [Row("[TestCase(1)]\n[TestCase(2)]", "int value", "[VerifyTest]\n[Row(1)]\n[Row(2)]")]
    [Row("[TestCase(1), TestCase(2)]", "int value", "[VerifyTest, Row(1), Row(2)]")]
    [Row("[Test]\n[TestCase(1)]", "int value", "[VerifyTest]\n[Row(1)]")]
    [Row("[TestCase(arg: 1)]", "int value", "[VerifyTest]\n[Row(1)]")]
    [Row("[TestCase(1, 2)]", "int value, long other", "[VerifyTest]\n[Row(1, 2)]")]
    [Row("[TestCase(null)]", "string? value", "[VerifyTest]\n[Row(null)]")]
    [Row("[TestCase(1, TestName = \"one\")]", "int value", "[VerifyTest]\n[Row(1, DisplayName = \"one\")]")]
    [Row("[TestCase(1, Ignore = \"flaky\")]", "int value", "[VerifyTest]\n[Row(1, Skip = \"flaky\")]")]
    [Row("[TestCase(1, IgnoreReason = \"flaky\")]", "int value", "[VerifyTest]\n[Row(1, Skip = \"flaky\")]")]
    [Row("[TestCase(1, Category = \"Fast,Pay\")]", "int value", "[VerifyTest]\n[Row(1, Categories = [\"Fast\", \"Pay\"])]")]
    [Row("[TestCase(1, Category = \"Fast\")]", "int value", "[VerifyTest]\n[Row(1, Categories = [\"Fast\"])]")]
    [Row("[TestCase(1, Category = null)]", "int value", "[VerifyTest]\n[Row(1)]")]
    [Row("[Test]\n[Category(\"Fast\")]", "", "[VerifyTest]\n[Category(\"Fast\")]")]
    [Row("[Test, Category(\"Fast\"), Category(\"Pay\")]", "", "[VerifyTest, Category(\"Fast\"), Category(\"Pay\")]")]
    [Row("[TestCase(1)]\n[NUnit.Framework.Category(\"Fast\")]", "int value", "[VerifyTest]\n[Row(1)]\n[Category(\"Fast\")]")]
    [Row("[TestCase(1, Explicit = false, TestName = null)]", "int value", "[VerifyTest]\n[Row(1)]")]
    [Row("[Test]\n[Ignore(\"later\")]", "", "[VerifyTest]\n[Skip(\"later\")]")]
    [Row("[Test]\n[Explicit]", "", "[VerifyTest]\n[Explicit]")]
    [Row("[Test, Explicit()]", "", "[VerifyTest, Explicit]")]
    [Row("[Test]\n[Timeout(2000)]", "", "[VerifyTest]\n[TimeLimit(2000)]")]
    [Row("[Test]\n[Timeout(0)]", "", "[VerifyTest]\n[TimeLimit(0)]")]
    [Row("[Test]\n[CancelAfter(500)]", "System.Threading.CancellationToken token", "[VerifyTest]\n[TimeLimit(500)]")]
    [Row("[TestCase(1)]\n[CancelAfter(500)]", "int value, System.Threading.CancellationToken token", "[VerifyTest]\n[Row(1)]\n[TimeLimit(500)]")]
    [Row("[Test]\n[Repeat(3)]", "", "[VerifyTest]\n[Repeat(3)]")]
    [Row("[Test]\n[Repeat(3, true)]", "", "[VerifyTest]\n[Repeat(3)]")]
    [Row("[Test]\n[Repeat(3, StopOnFailure = true)]", "", "[VerifyTest]\n[Repeat(3)]")]
    [Row("[Test]\n[NonParallelizable]", "", "[VerifyTest]\n[NotInParallel]")]
    [Row("[Test, NonParallelizable()]", "", "[VerifyTest, NotInParallel]")]
    [Row("[TestCase(1)]\n[NonParallelizableAttribute]", "int value", "[VerifyTest]\n[Row(1)]\n[NotInParallel]")]
    public async Task The_fix_writes_the_attributes_of_one_test(string attributes, string parameters, string expected, CancellationToken cancellationToken)
    {
        var fixedSource = await AttributeFix.Fix(Test(attributes, parameters), cancellationToken);

        Assert.Equal(Fixed(expected, parameters), fixedSource);
        var document = AttributeFix.Document(fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(document, cancellationToken));
        Assert.Empty(await AttributeFix.TestDiagnostics(document, cancellationToken));
    }

    [VerifyTest]
    [Row("[Values(1, 2)] int value", "[Values(1, 2)] int value")]
    [Row("[NUnit.Framework.Values(1, 2)] int value", "[Values(1, 2)] int value")]
    [Row("[ValuesAttribute(1)] long value", "[Values(1)] long value")]
    [Row("[Values] bool value", "[Values] bool value")]
    [Row("[Values()] bool? value", "[Values] bool? value")]
    [Row("[Values] Size value", "[Values] Size value")]
    [Row("[Values(null, \"EUR\")] string? value", "[Values(null, \"EUR\")] string? value")]
    [Row("[Values(1, 2)] int value, [Values] bool fast", "[Values(1, 2)] int value, [Values] bool fast")]
    [Row("[Values(1)] int value, System.Threading.CancellationToken token", "[Values(1)] int value, System.Threading.CancellationToken token")]
    public async Task The_fix_writes_Values_on_the_parameters(string parameters, string expected, CancellationToken cancellationToken)
    {
        var fixedSource = await AttributeFix.Fix(Test("[Test]", parameters), cancellationToken);

        Assert.Equal(Fixed("[VerifyTest]", expected), fixedSource);
        var document = AttributeFix.Document(fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(document, cancellationToken));
        Assert.Empty(await AttributeFix.TestDiagnostics(document, cancellationToken));
    }

    /// <summary>
    /// NUnit makes a test case for each combination of the values of the parameters with <c>[Values]</c>, and a
    /// <c>bool</c> without values takes <c>true</c> and <c>false</c>. The generator registers the same four tests for
    /// the fixed method.
    /// </summary>
    [VerifyTest]
    public async Task The_fixed_Values_register_a_test_for_each_combination_as_NUnit_does(CancellationToken cancellationToken)
    {
        var fixedSource = await AttributeFix.Fix(Test("[Test]", "[Values(1, 2)] int value, [Values] bool fast"), cancellationToken);

        var ids = await RowIds(fixedSource, cancellationToken);

        Assert.Equal(
            [
                "#row(System.Int32:1,System.Boolean:false)",
                "#row(System.Int32:1,System.Boolean:true)",
                "#row(System.Int32:2,System.Boolean:false)",
                "#row(System.Int32:2,System.Boolean:true)",
            ],
            ids);
    }

    /// <summary>
    /// The fixed attributes bind to the VerificationGlue.Tests attributes while the file keeps <c>using NUnit.Framework;</c>.
    /// The generator registers the test as explicit, run three times and limited to 2 seconds, as NUnit runs it.
    /// </summary>
    [VerifyTest]
    public async Task The_fixed_Explicit_Repeat_and_Timeout_register_the_same_test_settings(CancellationToken cancellationToken)
    {
        const string before = """
            using NUnit.Framework;

            namespace Shop;

            public class OrderTests
            {
                [Test]
                [Explicit]
                [Repeat(3)]
                [Timeout(2000)]
                public void Totals() => Assert.That(true);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Contains("[VerificationGlue.Tests.Explicit]", fixedSource, StringComparison.Ordinal);
        Assert.Contains("[VerificationGlue.Tests.Repeat(3)]", fixedSource, StringComparison.Ordinal);
        var generated = await AttributeFix.Generated(fixedSource, cancellationToken);
        Assert.Contains("isExplicit: true", generated, StringComparison.Ordinal);
        Assert.Contains("timeLimit: 2000", generated, StringComparison.Ordinal);
        Assert.Contains("repeat: 3", generated, StringComparison.Ordinal);
    }

    [VerifyTest]
    [Row("[Test(Description = \"Totals one order\")]", "")]
    [Row("[Test(Author = \"Sam\")]", "")]
    [Row("[Test(ExpectedResult = 1)]", "")]
    [Row("[TestCase(1, ExpectedResult = 2)]", "int value")]
    [Row("[TestCase(1, Explicit = true)]", "int value")]
    [Row("[TestCase(1, Reason = \"slow\")]", "int value")]
    [Row("[TestCase(1, Description = \"one\")]", "int value")]
    [Row("[TestCase(1, Until = \"2030-01-01\")]", "int value")]
    [Row("[TestCase(1, IncludePlatform = \"Win\")]", "int value")]
    [Row("[TestCase(1, TestName = \"{m}_one\")]", "int value")]
    [Row("[TestCase(1, Ignore = \"a\", IgnoreReason = \"b\")]", "int value")]
    [Row("[TestCase(1, Ignore = \"\")]", "int value")]
    [Row("[TestCase(1, Category = \"Fast,\")]", "int value")]
    [Row("[TestCase(\"2030-01-01\")]", "DateTime value")]
    [Row("[TestCase(1.5)]", "decimal value")]
    [Row("[TestCase(1, 2)]", "int value")]
    [Row("[TestCase(1)]", "int value, int other")]
    [Row("[TestCase(new object[] { \"a\", \"b\" })]", "object[] values")]
    [Row("[TestCase]", "")]
    [Row("[TestCaseSource(nameof(OrderTests.Cases))]", "int value")]
    [Row("[Test]", "int value")]
    [Row("[Test]\n[Ignore(\"later\", Until = \"2030-01-01\")]", "")]
    [Row("[Test]\n[Explicit(\"slow\")]", "")]
    [Row("[Test]\n[Timeout(-1)]", "")]
    [Row("[Test]\n[Repeat(0)]", "")]
    [Row("[Test]\n[Repeat(3, false)]", "")]
    [Row("[Test]\n[Repeat(3, StopOnFailure = false)]", "")]
    [Row("[Test]\n[Retry(3)]", "")]
    [Row("[Test]\n[Culture(\"fr-FR\")]", "")]
    [Row("[Test]\n[Sequential]", "[Values(1, 2)] int value, [Values(3, 4)] int other")]
    [Row("[Test]", "[Range(1, 3)] int value")]
    [Row("[Test]", "[Values(1, 2)] int value, [Range(1, 3)] int other")]
    [Row("[Test]", "int value, [Values(1, 2)] int other")]
    [Row("[Test]", "[Values(1.5)] decimal value")]
    [Row("[Test]", "[Values] int value")]
    [Row("[Test]", "[Values] Speed value")]
    [Row("[TestCase(1)]", "[Values(2)] int value")]
    [Row("[SlowTest]", "")]
    public async Task A_test_with_an_attribute_the_map_cannot_rewrite_gets_no_fix(string attributes, string parameters, CancellationToken cancellationToken)
    {
        await NoFix(Test(attributes, parameters), cancellationToken);
    }

    [VerifyTest]
    [Row("[TestFixture(\"EUR\")]")]
    [Row("[TestFixture(Category = \"Pay\")]")]
    [Row("[TestFixture]\n[Parallelizable]")]
    [Row("[NonParallelizable]\n[Parallelizable]")]
    [Row("[Category(\"Pay\")]\n[Explicit]")]
    [Row("[Explicit]")]
    public async Task A_test_of_a_class_with_an_NUnit_attribute_gets_no_fix(string classAttributes, CancellationToken cancellationToken)
    {
        await NoFix(
            $$"""
            using NUnit.Framework;

            {{classAttributes}}
            public class OrderTests
            {
                public OrderTests() { }

                public OrderTests(string currency) { }

                [Test]
                public void Totals() { }
            }
            """,
            cancellationToken);
    }

    [VerifyTest]
    [Row("SetUp")]
    [Row("TearDown")]
    [Row("OneTimeSetUp")]
    [Row("OneTimeTearDown")]
    public async Task A_test_of_a_class_with_a_lifecycle_method_gets_no_fix(string lifecycle, CancellationToken cancellationToken)
    {
        await NoFix(
            $$"""
            using NUnit.Framework;

            public class OrderTests
            {
                [{{lifecycle}}]
                public void Prepare() { }

                [Test]
                public void Totals() { }
            }
            """,
            cancellationToken);
    }

    [VerifyTest]
    public async Task A_test_whose_base_class_has_a_SetUp_method_gets_no_fix(CancellationToken cancellationToken)
    {
        await NoFix(
            """
            using NUnit.Framework;

            public abstract class DatabaseTests
            {
                [SetUp]
                public void Seed() { }
            }

            public class OrderTests : DatabaseTests
            {
                [Test]
                public void Totals() { }
            }
            """,
            cancellationToken);
    }

    /// <summary>
    /// <c>[NonParallelizable]</c> on the class becomes <c>[NotInParallel]</c> on the class, so the generator puts each
    /// test of the class in the exclusive group <c>not-in-parallel</c>.
    /// </summary>
    [VerifyTest]
    public async Task The_fix_writes_NonParallelizable_on_the_class_as_NotInParallel(CancellationToken cancellationToken)
    {
        const string before = """
            using NUnit.Framework;

            namespace Shop;

            [TestFixture]
            [NonParallelizable]
            public class SettingsTests
            {
                [Test]
                public void Reads_the_currency() { }

                [Test]
                [NonParallelizable]
                public void Reads_the_region() { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using VerificationGlue.Tests;

            namespace Shop;

            [NotInParallel]
            public class SettingsTests
            {
                [VerifyTest]
                public void Reads_the_currency() { }

                [VerifyTest]
                [NotInParallel]
                public void Reads_the_region() { }
            }
            """,
            fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
        var generated = await AttributeFix.Generated(fixedSource, cancellationToken);
        Assert.Contains("group: \"not-in-parallel\"", generated, StringComparison.Ordinal);
    }

    [VerifyTest]
    public async Task The_fix_of_one_test_writes_NonParallelizable_on_the_class_and_leaves_the_other_tests(CancellationToken cancellationToken)
    {
        const string before = """
            using NUnit.Framework;

            [NonParallelizable]
            public class SettingsTests
            {
                [Test]
                public void Reads_the_currency() { }

                [Test(Description = "Reads the region")]
                public void Reads_the_region() { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using NUnit.Framework;
            using VerificationGlue.Tests;

            [NotInParallel]
            public class SettingsTests
            {
                [VerifyTest]
                public void Reads_the_currency() { }

                [Test(Description = "Reads the region")]
                public void Reads_the_region() { }
            }
            """,
            fixedSource);
        Assert.Single(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    public async Task A_test_whose_base_class_or_other_part_has_NonParallelizable_gets_no_fix(CancellationToken cancellationToken)
    {
        await NoFix(
            """
            using NUnit.Framework;

            [NonParallelizable]
            public abstract class DatabaseTests { }

            public class OrderTests : DatabaseTests
            {
                [Test]
                public void Totals() { }
            }
            """,
            cancellationToken);
        await NoFix(
            """
            using NUnit.Framework;

            [NonParallelizable]
            public partial class OrderTests { }

            public partial class OrderTests
            {
                [Test]
                public void Totals() { }
            }
            """,
            cancellationToken);
    }

    /// <summary>
    /// NUnit and VerificationGlue.Tests both declare <c>CategoryAttribute</c>. The file keeps <c>using NUnit.Framework;</c>
    /// for <c>Assert</c>, so the fix writes the <c>[Category]</c> it writes on the class and the method in full, and the
    /// one of a test it leaves in full with <c>NUnit.Framework</c>, so that no name reports CS0104.
    /// </summary>
    [VerifyTest]
    public async Task The_fix_writes_Category_in_full_while_NUnit_Framework_stays_imported(CancellationToken cancellationToken)
    {
        const string before = """
            using NUnit.Framework;

            namespace Shop;

            [TestFixture]
            [Category("Pay")]
            public class OrderTests
            {
                [Test]
                [Category("Slow")]
                public void Saves() => Assert.That(true);

                [Test]
                [Category("Slow")]
                [Retry(3)]
                public void Prints() => Assert.That(true);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using NUnit.Framework;
            using VerificationGlue.Tests;

            namespace Shop;

            [VerificationGlue.Tests.Category("Pay")]
            public class OrderTests
            {
                [VerifyTest]
                [VerificationGlue.Tests.Category("Slow")]
                public void Saves() => Assert.That(true);

                [Test]
                [NUnit.Framework.Category("Slow")]
                [NUnit.Framework.Retry(3)]
                public void Prints() => Assert.That(true);
            }
            """,
            fixedSource);
        var remaining = Assert.Single(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
        Assert.Equal("Prints", remaining.Location.SourceTree!.GetText(cancellationToken).ToString(remaining.Location.SourceSpan));
        Assert.Empty(await AttributeFix.TestDiagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    /// <summary>A <c>[Category]</c> on the class becomes the <c>[Category]</c> of VerificationGlue.Tests, so it no longer stops the fix.</summary>
    [VerifyTest]
    public async Task The_fix_writes_Category_on_the_class_as_Category(CancellationToken cancellationToken)
    {
        const string before = """
            using NUnit.Framework;

            namespace Shop;

            [Category("Pay")]
            public class OrderTests
            {
                [TestCase(1, Category = "Bulk,Slow")]
                public void Totals(int value) { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using VerificationGlue.Tests;

            namespace Shop;

            [Category("Pay")]
            public class OrderTests
            {
                [VerifyTest]
                [Row(1, Categories = ["Bulk", "Slow"])]
                public void Totals(int value) { }
            }
            """,
            fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
        Assert.Empty(await AttributeFix.TestDiagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    public async Task The_fix_removes_TestFixture_and_keeps_the_other_class_attributes(CancellationToken cancellationToken)
    {
        const string before = """
            using System;
            using NUnit.Framework;

            namespace Shop
            {
                [TestFixture, Obsolete("Use the new totals")]
                public class OrderTests
                {
                    [Test]
                    public void Totals() { }
                }
            }
            """;

        var fixedSource = await AttributeFix.Fix(before, cancellationToken);

        Assert.Equal(
            """
            using System;
            using VerificationGlue.Tests;

            namespace Shop
            {
                [Obsolete("Use the new totals")]
                public class OrderTests
                {
                    [VerifyTest]
                    public void Totals() { }
                }
            }
            """,
            fixedSource);
    }

    [VerifyTest]
    public async Task The_fix_of_one_test_removes_TestFixture_and_leaves_the_other_tests(CancellationToken cancellationToken)
    {
        const string before = """
            using NUnit.Framework;

            namespace Shop
            {
                // Totals of an order.
                [TestFixture()]
                public class OrderTests
                {
                    [Test]
                    public void Totals() { }

                    [Test]
                    public void Ships() { }
                }
            }
            """;

        var document = AttributeFix.Document(before);
        var diagnostics = await AttributeFix.Diagnostics(document, cancellationToken);
        var fixedSource = await AttributeFix.Apply(document, diagnostics.Single(diagnostic => diagnostic.GetMessage().StartsWith("'Totals'", StringComparison.Ordinal)), cancellationToken);

        Assert.Equal(
            """
            using NUnit.Framework;
            using VerificationGlue.Tests;

            namespace Shop
            {
                // Totals of an order.
                public class OrderTests
                {
                    [VerifyTest]
                    public void Totals() { }

                    [Test]
                    public void Ships() { }
                }
            }
            """,
            fixedSource);
    }

    [VerifyTest]
    public async Task The_fix_writes_the_shared_names_of_a_test_it_leaves_in_full_with_NUnit_Framework(CancellationToken cancellationToken)
    {
        const string before = """
            using NUnit.Framework;

            public class OrderTests
            {
                [Test]
                public void Totals() => Assert.That(true);

                [Test]
                [Retry(3)]
                [Culture("fr-FR")]
                public void Ships() => Assert.That(true);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using NUnit.Framework;
            using VerificationGlue.Tests;

            public class OrderTests
            {
                [VerifyTest]
                public void Totals() => Assert.That(true);

                [Test]
                [NUnit.Framework.Retry(3)]
                [NUnit.Framework.Culture("fr-FR")]
                public void Ships() => Assert.That(true);
            }
            """,
            fixedSource);
        Assert.Single(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    public async Task The_fix_writes_shared_names_in_full_when_a_global_using_imports_NUnit_Framework(CancellationToken cancellationToken)
    {
        const string before = """
            namespace Shop;

            public class OrderTests
            {
                [Test]
                [Explicit]
                public void Totals([Values] bool member) { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken, globalUsings: "global using NUnit.Framework;\n");

        Assert.Equal(
            """
            using VerificationGlue.Tests;

            namespace Shop;

            public class OrderTests
            {
                [VerifyTest]
                [VerificationGlue.Tests.Explicit]
                public void Totals([VerificationGlue.Tests.Values] bool member) { }
            }
            """,
            fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource, "global using NUnit.Framework;\n"), cancellationToken));
    }

    private static async Task NoFix(string source, CancellationToken cancellationToken)
    {
        var document = AttributeFix.Document(source);
        var diagnostic = Assert.Single(await AttributeFix.Diagnostics(document, cancellationToken));

        Assert.Empty(await AttributeFix.Actions(document, diagnostic, cancellationToken));
        Assert.Equal(source, await AttributeFix.FixAll(source, cancellationToken));
    }

    /// <summary>The <c>#row(...)</c> segments of the test IDs that the generator writes for the source.</summary>
    private static async Task<IReadOnlyList<string>> RowIds(string source, CancellationToken cancellationToken) =>
        System.Text.RegularExpressions.Regex.Matches(await AttributeFix.Generated(source, cancellationToken), "#row\\([^)\"]*\\)").Select(match => match.Value).Distinct().ToList();

    private static string Test(string attributes, string parameters) => $$"""
        using System;
        using NUnit.Framework;

        namespace Shop;

        public enum Size { Small, Large }

        public enum Speed { Slow, Fast, Quick = Fast }

        public class OrderTests
        {
            public static int[] Cases => new[] { 1 };

            {{attributes.Replace("\n", "\n    ")}}
            public void Totals({{parameters}})
            {
            }
        }
        """;

    private static string Fixed(string attributes, string parameters) =>
        Test(attributes, parameters).Replace("using System;\nusing NUnit.Framework;\n", "using System;\nusing VerificationGlue.Tests;\n");
}
