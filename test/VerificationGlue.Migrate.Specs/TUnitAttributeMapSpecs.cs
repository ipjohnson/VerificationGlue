using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Migrate.Specs;

/// <summary>
/// TestAttributeCodeFix writes the TUnit attributes of a method that VGT0023 reports as VerificationGlue.Tests attributes.
/// The TUnit types are stubs with the names, constructors and properties of TUnit.Core 1.85, in <see cref="TUnitStubs"/>.
/// </summary>
public class TUnitAttributeMapSpecs
{
    [VerifyTest]
    public async Task Fix_all_writes_Test_Arguments_and_Skip_tests_bound_to_VerificationGlue_Tests_and_leaves_a_MethodDataSource_test(CancellationToken cancellationToken)
    {
        const string before = """
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using TUnit.Assertions;
            using TUnit.Assertions.Extensions;
            using TUnit.Core;

            namespace Shop;

            /// <summary>Checkout totals.</summary>
            public class CheckoutTests
            {
                public static IEnumerable<int> Quantities() => [1, 2];

                [Test]
                public async Task Total_multiplies_quantity_and_price() => await Assert.That(2 * 10).IsEqualTo(20);

                [Test]
                [Arguments(2, 10, 20)]
                [Arguments(3, 5, 15, Skip = "Prices change on Monday")]
                public async Task Totals(int qty, int price, int expected) => await Assert.That(qty * price).IsEqualTo(expected);

                [Test]
                [Skip("The printer is offline")]
                public async Task Prints_a_receipt() => await Assert.That(true).IsEqualTo(true);

                [Test]
                [MethodDataSource(nameof(Quantities))]
                [Skip("Needs stock data")]
                public async Task Counts(int qty) => await Assert.That(qty > 0).IsEqualTo(true);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using TUnit.Assertions;
            using TUnit.Assertions.Extensions;
            using TUnit.Core;
            using VerificationGlue.Tests;

            namespace Shop;

            /// <summary>Checkout totals.</summary>
            public class CheckoutTests
            {
                public static IEnumerable<int> Quantities() => [1, 2];

                [VerifyTest]
                public async Task Total_multiplies_quantity_and_price() => await Assert.That(2 * 10).IsEqualTo(20);

                [VerifyTest]
                [Row(2, 10, 20)]
                [Row(3, 5, 15, Skip = "Prices change on Monday")]
                public async Task Totals(int qty, int price, int expected) => await Assert.That(qty * price).IsEqualTo(expected);

                [VerifyTest]
                [VerificationGlue.Tests.Skip("The printer is offline")]
                public async Task Prints_a_receipt() => await Assert.That(true).IsEqualTo(true);

                [Test]
                [MethodDataSource(nameof(Quantities))]
                [TUnit.Core.Skip("Needs stock data")]
                public async Task Counts(int qty) => await Assert.That(qty > 0).IsEqualTo(true);
            }
            """,
            fixedSource);
        var remaining = Assert.Single(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
        Assert.Equal("Counts", remaining.Location.SourceTree!.GetText(cancellationToken).ToString(remaining.Location.SourceSpan));
        Assert.Equal(
            ["VerificationGlue.Tests.VerifyTestAttribute", "VerificationGlue.Tests.SkipAttribute"],
            await Bound(fixedSource, "Prints_a_receipt", null, cancellationToken));
        Assert.Equal(
            ["TUnit.Core.TestAttribute", "TUnit.Core.MethodDataSourceAttribute", "TUnit.Core.SkipAttribute"],
            await Bound(fixedSource, "Counts", null, cancellationToken));
        Assert.Empty(await AttributeFix.TestDiagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    public async Task Fix_all_removes_using_TUnit_Core_and_keeps_the_TUnit_Assertions_usings(CancellationToken cancellationToken)
    {
        const string before = """
            using System.Threading.Tasks;
            using TUnit.Assertions;
            using TUnit.Assertions.Extensions;
            using TUnit.Core;

            namespace Shop;

            public class OrderTests
            {
                [Test]
                [Arguments(2, 20)]
                public async Task Totals(int qty, int total) => await Assert.That(qty * 10).IsEqualTo(total);

                [Test]
                [Skip("Shipping moves to a new service")]
                public async Task Ships() => await Assert.That(true).IsEqualTo(true);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using System.Threading.Tasks;
            using TUnit.Assertions;
            using TUnit.Assertions.Extensions;
            using VerificationGlue.Tests;

            namespace Shop;

            public class OrderTests
            {
                [VerifyTest]
                [Row(2, 20)]
                public async Task Totals(int qty, int total) => await Assert.That(qty * 10).IsEqualTo(total);

                [VerifyTest]
                [Skip("Shipping moves to a new service")]
                public async Task Ships() => await Assert.That(true).IsEqualTo(true);
            }
            """,
            fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
        Assert.Equal(
            ["VerificationGlue.Tests.VerifyTestAttribute", "VerificationGlue.Tests.SkipAttribute"],
            await Bound(fixedSource, "Ships", null, cancellationToken));
    }

    /// <summary>
    /// The TUnit package adds <c>global using TUnit.Core;</c> to the project, so the namespace stays imported and the
    /// fix writes <c>[Skip]</c> in full to bind it to VerificationGlue.Tests.
    /// </summary>
    [VerifyTest]
    public async Task The_fix_writes_Skip_in_full_when_a_global_using_imports_TUnit_Core(CancellationToken cancellationToken)
    {
        const string globalUsings = "global using TUnit.Core;\n";
        const string before = """
            namespace Shop;

            public class OrderTests
            {
                [Test]
                [Skip("later")]
                public void Totals() { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken, globalUsings);

        Assert.Equal(
            """
            using VerificationGlue.Tests;

            namespace Shop;

            public class OrderTests
            {
                [VerifyTest]
                [VerificationGlue.Tests.Skip("later")]
                public void Totals() { }
            }
            """,
            fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource, globalUsings), cancellationToken));
        Assert.Equal(
            ["VerificationGlue.Tests.VerifyTestAttribute", "VerificationGlue.Tests.SkipAttribute"],
            await Bound(fixedSource, "Totals", globalUsings, cancellationToken));
    }

    [VerifyTest]
    [Row("[Test]", "", "[VerifyTest]")]
    [Row("[Test()]", "", "[VerifyTest]")]
    [Row("[TUnit.Core.Test]", "", "[VerifyTest]")]
    [Row("[TestAttribute]", "", "[VerifyTest]")]
    [Row("[Test]\n[Obsolete(\"Use the new total\")]", "", "[VerifyTest]\n[Obsolete(\"Use the new total\")]")]
    [Row("[Test]\n[Arguments(1)]\n[Arguments(2)]", "int value", "[VerifyTest]\n[Row(1)]\n[Row(2)]")]
    [Row("[Test, Arguments(1), Arguments(2)]", "int value", "[VerifyTest, Row(1), Row(2)]")]
    [Row("[Test]\n[Arguments(1, 2)]", "int value, long other", "[VerifyTest]\n[Row(1, 2)]")]
    [Row("[Test]\n[Arguments(null)]", "string? value", "[VerifyTest]\n[Row(null)]")]
    [Row("[Test]\n[Arguments(1, Skip = \"flaky\")]", "int value", "[VerifyTest]\n[Row(1, Skip = \"flaky\")]")]
    [Row("[Test]\n[Arguments(1, DisplayName = \"one\")]", "int value", "[VerifyTest]\n[Row(1, DisplayName = \"one\")]")]
    [Row("[Test]\n[Arguments(1, Categories = new[] { \"Fast\", \"Pay\" })]", "int value", "[VerifyTest]\n[Row(1, Categories = new[] { \"Fast\", \"Pay\" })]")]
    [Row("[Test]\n[Arguments(1, Categories = [\"Fast\"])]", "int value", "[VerifyTest]\n[Row(1, Categories = [\"Fast\"])]")]
    [Row("[Test]\n[Arguments(1, Categories = [], DisplayName = \"one\")]", "int value", "[VerifyTest]\n[Row(1, DisplayName = \"one\")]")]
    [Row("[Test]\n[Arguments(1, Skip = null, DisplayName = null)]", "int value", "[VerifyTest]\n[Row(1)]")]
    [Row("[Test]\n[Arguments(1)]", "int value, System.Threading.CancellationToken token", "[VerifyTest]\n[Row(1)]")]
    [Row("[Test]\n[Skip(\"later\")]", "", "[VerifyTest]\n[Skip(\"later\")]")]
    [Row("[Test]\n[Category(\"Fast\")]", "", "[VerifyTest]\n[Category(\"Fast\")]")]
    [Row("[Test]\n[Category(\"Fast\")]\n[Category(\"Pay\")]", "", "[VerifyTest]\n[Category(\"Fast\")]\n[Category(\"Pay\")]")]
    [Row("[Test]\n[RunOn(TUnit.Core.Enums.OS.Linux)]", "", "[VerifyTest]\n[RunWhen<OnLinux>]")]
    [Row("[Test]\n[RunOn(TUnit.Core.Enums.OS.Windows)]", "", "[VerifyTest]\n[RunWhen<OnWindows>]")]
    [Row("[Test]\n[RunOn(TUnit.Core.Enums.OS.MacOs)]", "", "[VerifyTest]\n[RunWhen<OnMacOS>]")]
    [Row("[Test, RunOn(TUnit.Core.Enums.OS.Linux)]", "", "[VerifyTest, RunWhen<OnLinux>]")]
    [Row("[Test]\n[Property(\"Owner\", \"Sam\")]", "", "[VerifyTest]\n[Trait(\"Owner\", \"Sam\")]")]
    [Row("[Test]\n[Timeout(2000)]", "System.Threading.CancellationToken token", "[VerifyTest]\n[TimeLimit(2000)]")]
    [Row("[Test, Category(\"Fast\"), Timeout(500)]", "", "[VerifyTest, Category(\"Fast\"), TimeLimit(500)]")]
    [Row("[Test]\n[NotInParallel]", "", "[VerifyTest]\n[NotInParallel]")]
    [Row("[Test]\n[NotInParallel()]", "", "[VerifyTest]\n[NotInParallel]")]
    [Row("[Test]\n[TUnit.Core.NotInParallelAttribute]", "", "[VerifyTest]\n[NotInParallel]")]
    [Row("[Test]\n[NotInParallel(\"Database\")]", "", "[VerifyTest]\n[NotInParallel(\"Database\")]")]
    [Row("[Test]\n[NotInParallel(constraintKey: \"Database\")]", "", "[VerifyTest]\n[NotInParallel(\"Database\")]")]
    [Row("[Test]\n[NotInParallel(new[] { \"Database\", \"Cache\" })]", "", "[VerifyTest]\n[NotInParallel(\"Database\", \"Cache\")]")]
    [Row("[Test]\n[NotInParallel(new string[] { \"Database\" })]", "", "[VerifyTest]\n[NotInParallel(\"Database\")]")]
    [Row("[Test]\n[NotInParallel([\"Database\", \"Cache\"])]", "", "[VerifyTest]\n[NotInParallel(\"Database\", \"Cache\")]")]
    [Row("[Test, NotInParallel(\"Database\")]", "", "[VerifyTest, NotInParallel(\"Database\")]")]
    public async Task The_fix_writes_the_attributes_of_one_test(string attributes, string parameters, string expected, CancellationToken cancellationToken)
    {
        var fixedSource = await AttributeFix.Fix(Test(attributes, parameters), cancellationToken);

        Assert.Equal(Fixed(expected, parameters), fixedSource);
        var document = AttributeFix.Document(fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(document, cancellationToken));
        Assert.Empty(await AttributeFix.TestDiagnostics(document, cancellationToken));
    }

    [VerifyTest]
    [Row("[Test]\n[MethodDataSource(nameof(OrderTests.Cases))]", "int value")]
    [Row("[Test]", "int value")]
    [Row("[Test]\n[Arguments(1, 2)]", "int value")]
    [Row("[Test]\n[Arguments(1)]", "int value, int other")]
    [Row("[Test]\n[Arguments(\"a\", \"b\")]", "string[] names")]
    [Row("[Test]\n[Arguments(new object[] { \"a\", \"b\" })]", "object[] values")]
    [Row("[Test]\n[Arguments(1.5)]", "decimal value")]
    [Row("[Test]\n[Arguments(1, DisplayName = \"Total of $value\")]", "int value")]
    [Row("[Test]\n[Arguments(1, Skip = \"\")]", "int value")]
    [Row("[Test]\n[Arguments(1, SkipIfEmpty = true)]", "int value")]
    [Row("[Test]\n[Arguments(1, Categories = new[] { \"\" })]", "int value")]
    [Row("[Test]\n[Arguments<int>(1)]", "int value")]
    [Row("[Test(\"OrderTests.cs\", 3)]", "")]
    [Row("[Test]\n[Skip(\"\")]", "")]
    [Row("[Test]\n[Timeout(0)]", "System.Threading.CancellationToken token")]
    [Row("[Test]\n[Repeat(3)]", "")]
    [Row("[Test]\n[Retry(3)]", "")]
    [Row("[Test]\n[Explicit]", "")]
    [Row("[Test]\n[DependsOn(nameof(OrderTests.Seeds))]", "")]
    [Row("[Test]\n[DisplayName(\"Totals an order\")]", "")]
    [Row("[Test]\n[NotInParallel(Order = 1)]", "")]
    [Row("[Test]\n[NotInParallel(\"Database\", Order = 1)]", "")]
    [Row("[Test]\n[NotInParallel(\"\")]", "")]
    [Row("[Test]\n[NotInParallel(new string[0])]", "")]
    [Row("[Test]\n[ParallelGroup(\"Database\")]", "")]
    [Row("[Test]\n[MatrixDataSource]", "[Matrix(1, 2)] int value")]
    [Row("[Test]\n[SkipOnLinux]", "")]
    [Row("[Test]\n[RunOn(TUnit.Core.Enums.OS.Linux | TUnit.Core.Enums.OS.Windows)]", "")]
    [Row("[Test]\n[RunOn(TUnit.Core.Enums.OS.Browser)]", "")]
    [Row("[SlowTUnitTest]", "")]
    public async Task A_test_with_an_attribute_the_map_cannot_rewrite_gets_no_fix(string attributes, string parameters, CancellationToken cancellationToken)
    {
        await NoFix(Test(attributes, parameters), cancellationToken);
    }

    [VerifyTest]
    [Row("[Property(\"Owner\", \"Sam\")]")]
    [Row("[Skip(\"later\")]")]
    [Row("[NotInParallel(Order = 1)]")]
    [Row("[NotInParallel]\n[Property(\"Owner\", \"Sam\")]")]
    [Row("[Category(\"Pay\")]\n[RunOn(TUnit.Core.Enums.OS.Linux | TUnit.Core.Enums.OS.Windows)]")]
    [Row("[ParallelGroup(\"Database\")]")]
    [Row("[ClassDataSource<Database>]")]
    public async Task A_test_of_a_class_with_a_TUnit_attribute_gets_no_fix(string classAttributes, CancellationToken cancellationToken)
    {
        await NoFix(
            $$"""
            using TUnit.Core;

            public class Database { }

            {{classAttributes}}
            public class OrderTests
            {
                public OrderTests() { }

                public OrderTests(Database database) { }

                [Test]
                public void Totals() { }
            }
            """,
            cancellationToken);
    }

    /// <summary>
    /// <c>[NotInParallel]</c> on the class becomes the <c>[NotInParallel]</c> of VerificationGlue.Tests with the same
    /// keys, so it no longer stops the fix. The generator puts a test without keys in the exclusive group
    /// <c>not-in-parallel</c> and gives a test with keys the keys of its class and its method.
    /// </summary>
    [VerifyTest]
    public async Task Fix_all_writes_NotInParallel_on_the_class_with_its_keys(CancellationToken cancellationToken)
    {
        const string before = """
            using TUnit.Core;

            namespace Shop;

            [NotInParallel]
            public class SettingsTests
            {
                [Test]
                public void Reads_the_currency() { }
            }

            [NotInParallel(new[] { "Database", "Cache" })]
            public class OrderTests
            {
                [Test]
                public void Saves() { }

                [Test]
                [NotInParallel("Printer")]
                public void Prints() { }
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
            }

            [NotInParallel("Database", "Cache")]
            public class OrderTests
            {
                [VerifyTest]
                public void Saves() { }

                [VerifyTest]
                [NotInParallel("Printer")]
                public void Prints() { }
            }
            """,
            fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
        var generated = await AttributeFix.Generated(fixedSource, cancellationToken);
        Assert.Contains("group: \"not-in-parallel\"", generated, StringComparison.Ordinal);
        Assert.Contains("\"Database\", \"Cache\", \"Printer\"", generated, StringComparison.Ordinal);
    }

    /// <summary>
    /// TUnit.Core and VerificationGlue.Tests both declare <c>NotInParallelAttribute</c>. While a global using imports
    /// <c>TUnit.Core</c>, the fix writes the fixed <c>[NotInParallel]</c> on the class and the method in full, and the
    /// one of a test it leaves, which sets <c>Order</c>, in full with <c>TUnit.Core</c>, so that no name reports CS0104.
    /// </summary>
    [VerifyTest]
    public async Task The_fix_writes_NotInParallel_in_full_while_TUnit_Core_stays_imported(CancellationToken cancellationToken)
    {
        const string globalUsings = "global using TUnit.Core;\n";
        const string before = """
            namespace Shop;

            [NotInParallel]
            public class OrderTests
            {
                [Test]
                [NotInParallel("Database")]
                public void Saves() { }

                [Test]
                [NotInParallel("Database", Order = 1)]
                public void Prints() { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken, globalUsings);

        Assert.Equal(
            """
            using VerificationGlue.Tests;

            namespace Shop;

            [VerificationGlue.Tests.NotInParallel]
            public class OrderTests
            {
                [VerifyTest]
                [VerificationGlue.Tests.NotInParallel("Database")]
                public void Saves() { }

                [Test]
                [TUnit.Core.NotInParallel("Database", Order = 1)]
                public void Prints() { }
            }
            """,
            fixedSource);
        var remaining = Assert.Single(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource, globalUsings), cancellationToken));
        Assert.Equal("Prints", remaining.Location.SourceTree!.GetText(cancellationToken).ToString(remaining.Location.SourceSpan));
        Assert.Equal(
            ["VerificationGlue.Tests.VerifyTestAttribute", "VerificationGlue.Tests.NotInParallelAttribute"],
            await Bound(fixedSource, "Saves", globalUsings, cancellationToken));
        Assert.Equal(
            ["TUnit.Core.TestAttribute", "TUnit.Core.NotInParallelAttribute"],
            await Bound(fixedSource, "Prints", globalUsings, cancellationToken));
    }

    private const string SharedNamesBefore = """
        namespace Shop;

        public class ToolTests
        {
            private static bool Runs(string tool) => true;

            [Test]
            public void Builds() { }

            [Test]
            [NotInParallel(Order = 1)]
            public void Runs_node()
            {
                Skip.Unless(Runs("node"), "needs node");
            }

            [Test]
            public void Names_the_test()
            {
                TestContext? context = TestContext.Current;
            }
        }
        """;

    private const string SharedNamesFixed = """
        using VerificationGlue.Tests;

        namespace Shop;

        public class ToolTests
        {
            private static bool Runs(string tool) => true;

            [VerifyTest]
            public void Builds() { }

            [Test]
            [TUnit.Core.NotInParallel(Order = 1)]
            public void Runs_node()
            {
                TUnit.Core.Skip.Unless(Runs("node"), "needs node");
            }

            [Test]
            public void Names_the_test()
            {
                TUnit.Core.TestContext? context = TUnit.Core.TestContext.Current;
            }
        }
        """;

    /// <summary>
    /// TUnit.Core and VerificationGlue.Tests both declare <c>Skip</c> and <c>TestContext</c>. While a global using
    /// imports <c>TUnit.Core</c>, Fix all writes each use of them in a test it leaves in full with <c>TUnit.Core</c>, so
    /// that the file compiles and TUnit still runs those tests with its own types.
    /// </summary>
    [VerifyTest]
    public async Task Fix_all_writes_Skip_and_TestContext_of_the_tests_it_leaves_in_full_while_TUnit_Core_stays_imported(CancellationToken cancellationToken)
    {
        const string globalUsings = "global using TUnit.Core;\n";

        var fixedSource = await AttributeFix.FixAll(SharedNamesBefore, cancellationToken, globalUsings);

        Assert.Equal(SharedNamesFixed, fixedSource);
        Assert.Equal(2, (await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource, globalUsings), cancellationToken)).Length);
        Assert.Equal(["TUnit.Core.Skip"], await BodyTypes(fixedSource, "Runs_node", globalUsings, cancellationToken));
        Assert.Equal(["TUnit.Core.TestContext", "TUnit.Core.TestContext"], await BodyTypes(fixedSource, "Names_the_test", globalUsings, cancellationToken));
    }

    [VerifyTest]
    public async Task The_fix_of_one_test_writes_Skip_and_TestContext_of_the_tests_it_leaves_in_full_while_TUnit_Core_stays_imported(CancellationToken cancellationToken)
    {
        const string globalUsings = "global using TUnit.Core;\n";
        var document = AttributeFix.Document(SharedNamesBefore, globalUsings);
        var diagnostic = (await AttributeFix.Diagnostics(document, cancellationToken))
            .Single(found => found.Location.SourceTree!.GetText(cancellationToken).ToString(found.Location.SourceSpan) == "Builds");

        var fixedSource = await AttributeFix.Apply(document, diagnostic, cancellationToken);

        Assert.Equal(SharedNamesFixed, fixedSource);
        Assert.Equal(2, (await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource, globalUsings), cancellationToken)).Length);
        Assert.Equal(["TUnit.Core.Skip"], await BodyTypes(fixedSource, "Runs_node", globalUsings, cancellationToken));
    }

    /// <summary>
    /// The using directive of <c>TUnit.Core</c> stays while a test the fix leaves calls <c>Skip</c>, so the fix writes
    /// the call in full as it does for a global using.
    /// </summary>
    [VerifyTest]
    public async Task The_fix_writes_Skip_in_full_while_the_file_keeps_its_using_directive_of_TUnit_Core(CancellationToken cancellationToken)
    {
        const string before = """
            using TUnit.Core;

            namespace Shop;

            public class ToolTests
            {
                [Test]
                public void Builds() { }

                [Test]
                [NotInParallel(Order = 1)]
                public void Runs_node()
                {
                    Skip.Unless(true, "needs node");
                }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using TUnit.Core;
            using VerificationGlue.Tests;

            namespace Shop;

            public class ToolTests
            {
                [VerifyTest]
                public void Builds() { }

                [Test]
                [TUnit.Core.NotInParallel(Order = 1)]
                public void Runs_node()
                {
                    TUnit.Core.Skip.Unless(true, "needs node");
                }
            }
            """,
            fixedSource);
        Assert.Single(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
        Assert.Equal(["TUnit.Core.Skip"], await BodyTypes(fixedSource, "Runs_node", null, cancellationToken));
    }

    /// <summary>
    /// <c>[Category]</c> and a <c>[RunOn]</c> of one system on the class become <c>[Category]</c> and <c>[RunWhen]</c> on
    /// the class, so they no longer stop the fix. The using directive of <c>TUnit.Core.Enums</c> stays, because the fix
    /// removes only the using directive of <c>TUnit.Core</c>.
    /// </summary>
    [VerifyTest]
    public async Task Fix_all_writes_Category_and_RunOn_on_the_class_as_Category_and_RunWhen(CancellationToken cancellationToken)
    {
        const string before = """
            using TUnit.Core;
            using TUnit.Core.Enums;

            namespace Shop;

            [Category("Pay")]
            [RunOn(OS.Linux)]
            public class OrderTests
            {
                [Test]
                public void Saves() { }

                [Test]
                [Category("Slow")]
                [RunOn(OS.Linux)]
                [Arguments(1, Categories = ["Bulk"])]
                public void Prints(int copies) { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using TUnit.Core.Enums;
            using VerificationGlue.Tests;

            namespace Shop;

            [Category("Pay")]
            [RunWhen<OnLinux>]
            public class OrderTests
            {
                [VerifyTest]
                public void Saves() { }

                [VerifyTest]
                [Category("Slow")]
                [RunWhen<OnLinux>]
                [Row(1, Categories = ["Bulk"])]
                public void Prints(int copies) { }
            }
            """,
            fixedSource);
        var document = AttributeFix.Document(fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(document, cancellationToken));
        Assert.Empty(await AttributeFix.TestDiagnostics(document, cancellationToken));
        var generated = await AttributeFix.Generated(fixedSource, cancellationToken);
        Assert.Contains("Runs only when OnLinux is true.", generated, StringComparison.Ordinal);
    }

    /// <summary>
    /// TUnit.Core and VerificationGlue.Tests both declare <c>CategoryAttribute</c>. While a global using imports
    /// <c>TUnit.Core</c>, the fix writes the <c>[Category]</c> it writes in full, and the one of a test it leaves in full
    /// with <c>TUnit.Core</c>, so that no name reports CS0104.
    /// </summary>
    [VerifyTest]
    public async Task The_fix_writes_Category_in_full_while_TUnit_Core_stays_imported(CancellationToken cancellationToken)
    {
        const string globalUsings = "global using TUnit.Core;\n";
        const string before = """
            namespace Shop;

            [Category("Pay")]
            public class OrderTests
            {
                [Test]
                [Category("Slow")]
                public void Saves() { }

                [Test]
                [Category("Slow")]
                [Repeat(3)]
                public void Prints() { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken, globalUsings);

        Assert.Equal(
            """
            using VerificationGlue.Tests;

            namespace Shop;

            [VerificationGlue.Tests.Category("Pay")]
            public class OrderTests
            {
                [VerifyTest]
                [VerificationGlue.Tests.Category("Slow")]
                public void Saves() { }

                [Test]
                [TUnit.Core.Category("Slow")]
                [TUnit.Core.Repeat(3)]
                public void Prints() { }
            }
            """,
            fixedSource);
        var remaining = Assert.Single(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource, globalUsings), cancellationToken));
        Assert.Equal("Prints", remaining.Location.SourceTree!.GetText(cancellationToken).ToString(remaining.Location.SourceSpan));
        Assert.Equal(
            ["VerificationGlue.Tests.VerifyTestAttribute", "VerificationGlue.Tests.CategoryAttribute"],
            await Bound(fixedSource, "Saves", globalUsings, cancellationToken));
        Assert.Equal(
            ["TUnit.Core.TestAttribute", "TUnit.Core.CategoryAttribute", "TUnit.Core.RepeatAttribute"],
            await Bound(fixedSource, "Prints", globalUsings, cancellationToken));
    }

    [VerifyTest]
    public async Task A_test_whose_base_class_or_other_part_has_NotInParallel_gets_no_fix(CancellationToken cancellationToken)
    {
        await NoFix(
            """
            using TUnit.Core;

            [NotInParallel]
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
            using TUnit.Core;

            [NotInParallel]
            public partial class OrderTests { }

            public partial class OrderTests
            {
                [Test]
                public void Totals() { }
            }
            """,
            cancellationToken);
    }

    [VerifyTest]
    [Row("Before")]
    [Row("After")]
    [Row("BeforeEvery")]
    [Row("AfterEvery")]
    public async Task A_test_of_a_class_with_a_hook_method_gets_no_fix(string hook, CancellationToken cancellationToken)
    {
        await NoFix(
            $$"""
            using TUnit.Core;

            public class OrderTests
            {
                [{{hook}}(HookType.Test)]
                public static void Prepare() { }

                [Test]
                public void Totals() { }
            }
            """,
            cancellationToken);
    }

    [VerifyTest]
    public async Task A_test_whose_base_class_has_a_Before_method_gets_no_fix(CancellationToken cancellationToken)
    {
        await NoFix(
            """
            using TUnit.Core;

            public abstract class DatabaseTests
            {
                [Before(HookType.Test)]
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

    [VerifyTest]
    public async Task A_test_of_a_class_with_an_injected_property_gets_no_fix(CancellationToken cancellationToken)
    {
        await NoFix(
            """
            using TUnit.Core;

            public class Database { }

            public class OrderTests
            {
                [ClassDataSource<Database>]
                public required Database Database { get; init; }

                [Test]
                public void Totals() { }
            }
            """,
            cancellationToken);
    }

    [VerifyTest]
    public async Task A_test_of_a_class_that_implements_a_TUnit_interface_gets_no_fix(CancellationToken cancellationToken)
    {
        await NoFix(
            """
            using System.Threading.Tasks;
            using TUnit.Core;
            using TUnit.Core.Interfaces;

            public class OrderTests : IAsyncInitializer
            {
                public Task InitializeAsync() => Task.CompletedTask;

                [Test]
                public void Totals() { }
            }
            """,
            cancellationToken);
    }

    [VerifyTest]
    [Row("var name = TestContext.Current;")]
    [Row("Skip.Test(\"later\");")]
    public async Task A_test_whose_body_uses_a_TUnit_type_gets_no_fix(string statement, CancellationToken cancellationToken)
    {
        await NoFix(
            $$"""
            using TUnit.Core;

            public class OrderTests
            {
                [Test]
                public void Totals()
                {
                    {{statement}}
                }
            }
            """,
            cancellationToken);
    }

    private static async Task NoFix(string source, CancellationToken cancellationToken)
    {
        var document = AttributeFix.Document(source);
        var diagnostic = Assert.Single(await AttributeFix.Diagnostics(document, cancellationToken));

        Assert.Empty(await AttributeFix.Actions(document, diagnostic, cancellationToken));
        Assert.Equal(source, await AttributeFix.FixAll(source, cancellationToken));
    }

    /// <summary>The full names of the attribute classes that the attributes of the method bind to, in order.</summary>
    private static async Task<IReadOnlyList<string>> Bound(string source, string method, string? globalUsings, CancellationToken cancellationToken)
    {
        var document = AttributeFix.Document(source, globalUsings);
        var root = (await document.GetSyntaxRootAsync(cancellationToken))!;
        var model = (await document.GetSemanticModelAsync(cancellationToken))!;
        return root.DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .Single(declaration => declaration.Identifier.ValueText == method)
            .AttributeLists
            .SelectMany(list => list.Attributes)
            .Select(attribute => model.GetSymbolInfo(attribute, cancellationToken).Symbol?.ContainingType?.ToDisplayString() ?? "")
            .ToList();
    }

    /// <summary>The full names of the types that the names in the method's body bind to, in order.</summary>
    private static async Task<IReadOnlyList<string>> BodyTypes(string source, string method, string? globalUsings, CancellationToken cancellationToken)
    {
        var document = AttributeFix.Document(source, globalUsings);
        var root = (await document.GetSyntaxRootAsync(cancellationToken))!;
        var model = (await document.GetSemanticModelAsync(cancellationToken))!;
        return root.DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .Single(declaration => declaration.Identifier.ValueText == method)
            .Body!
            .DescendantNodes()
            .OfType<SimpleNameSyntax>()
            .Select(name => model.GetSymbolInfo(name, cancellationToken).Symbol)
            .OfType<INamedTypeSymbol>()
            .Where(type => type.SpecialType == SpecialType.None)
            .Select(type => type.ToDisplayString())
            .ToList();
    }

    private static string Test(string attributes, string parameters) => $$"""
        using System;
        using System.Threading.Tasks;
        using TUnit.Assertions;
        using TUnit.Assertions.Extensions;
        using TUnit.Core;

        namespace Shop;

        public class OrderTests
        {
            public static int[] Cases() => new[] { 1 };

            public void Seeds() { }

            {{attributes.Replace("\n", "\n    ")}}
            public async Task Totals({{parameters}}) => await Assert.That(1).IsEqualTo(1);
        }
        """;

    private static string Fixed(string attributes, string parameters) =>
        Test(attributes, parameters).Replace("using TUnit.Core;\n", "using VerificationGlue.Tests;\n");
}

/// <summary>Stubs of the TUnit.Core and TUnit.Assertions 1.85 types that the specs use, with TUnit's names, constructors and properties.</summary>
internal static class TUnitStubs
{
    public const string Source = """
        #nullable enable
        namespace TUnit.Core
        {
            using System;
            using System.Runtime.CompilerServices;

            public enum HookType { Test, Class, Assembly, TestSession, TestDiscovery }

            public abstract class BaseTestAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public class TestAttribute : BaseTestAttribute
            {
                public TestAttribute([CallerFilePath] string file = "", [CallerLineNumber] int line = 0) { }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
            public sealed class ArgumentsAttribute : Attribute
            {
                public ArgumentsAttribute(params object?[]? values) { }
                public string? Skip { get; set; }
                public string? DisplayName { get; set; }
                public string[]? Categories { get; set; }
                public bool SkipIfEmpty { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
            public sealed class ArgumentsAttribute<T>(T value) : Attribute
            {
                public string? Skip { get; set; }
            }

            [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
            public class SkipAttribute(string reason) : Attribute { }

            [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
            public class CategoryAttribute(string category) : Attribute { }

            public sealed class RunOnAttribute(TUnit.Core.Enums.OS OperatingSystem) : SkipAttribute("Test is restricted to run on the following operating systems: " + OperatingSystem) { }

            [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
            public class PropertyAttribute(string name, string value) : Attribute { }

            [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
            public class TimeoutAttribute(int timeoutInMilliseconds) : Attribute { }

            [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
            public class RepeatAttribute(int times) : Attribute { }

            [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
            public class RetryAttribute(int times) : Attribute
            {
                public int BackoffMs { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public sealed class ExplicitAttribute([CallerFilePath] string callerFile = "", [CallerMemberName] string callerMemberName = "") : Attribute { }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
            public class DependsOnAttribute(string testName) : Attribute
            {
                public bool ProceedOnFailure { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public sealed class DisplayNameAttribute(string displayName) : Attribute { }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = true)]
            public class MethodDataSourceAttribute(string methodNameProvidingDataSource) : Attribute { }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Parameter, AllowMultiple = true)]
            public sealed class ClassDataSourceAttribute<T> : Attribute { }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public sealed class MatrixDataSourceAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Parameter)]
            public class MatrixAttribute(params object?[]? objects) : Attribute { }

            [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
            public class NotInParallelAttribute : Attribute
            {
                public NotInParallelAttribute() { }
                public NotInParallelAttribute(string constraintKey) { }
                public NotInParallelAttribute(string[] constraintKeys) { }
                public string[] ConstraintKeys { get; } = [];
                public int Order { get; init; }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public class ParallelGroupAttribute(string group) : Attribute { }

            public abstract class HookAttribute(HookType hookType) : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class BeforeAttribute(HookType hookType, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : HookAttribute(hookType) { }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class AfterAttribute(HookType hookType, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : HookAttribute(hookType) { }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class BeforeEveryAttribute(HookType hookType, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : HookAttribute(hookType) { }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class AfterEveryAttribute(HookType hookType, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : HookAttribute(hookType) { }

            public class TestContext
            {
                public static TestContext? Current => null;
            }

            public static class Skip
            {
                public static void Test(string reason) => throw new InvalidOperationException(reason);

                public static void Unless(bool condition, string reason) { }
            }
        }

        namespace TUnit.Core.Enums
        {
            [System.Flags]
            public enum OS { Linux = 1, Windows = 2, MacOs = 4, Browser = 8 }
        }

        namespace TUnit.Core.Interfaces
        {
            public interface IAsyncInitializer
            {
                System.Threading.Tasks.Task InitializeAsync();
            }
        }

        namespace TUnit.Assertions
        {
            public static class Assert
            {
                public static ValueAssertion<T> That<T>(T value) => new();
            }

            public sealed class ValueAssertion<T> { }
        }

        namespace TUnit.Assertions.Extensions
        {
            public static class EqualityExtensions
            {
                public static System.Threading.Tasks.Task IsEqualTo<T>(this TUnit.Assertions.ValueAssertion<T> assertion, T expected) =>
                    System.Threading.Tasks.Task.CompletedTask;
            }
        }

        namespace Shop
        {
            public sealed class SlowTUnitTestAttribute : TUnit.Core.TestAttribute { }

            public sealed class SkipOnLinuxAttribute() : TUnit.Core.SkipAttribute("Not on Linux") { }
        }
        """;
}
