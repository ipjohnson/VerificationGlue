namespace VerificationGlue.Migrate.Specs;

/// <summary>
/// TestAttributeCodeFix writes the MSTest attributes of a method that VGT0023 reports as VerificationGlue.Tests
/// attributes. The MSTest types are stubs with the names, constructors and properties of MSTest.TestFramework 4, in
/// <see cref="MSTestStubs"/>.
/// </summary>
public class MSTestAttributeCodeFixSpecs
{
    [VerifyTest]
    public async Task Fix_all_writes_TestClass_TestMethod_and_DataRow_tests_as_VerifyTest_tests_and_leaves_a_DynamicData_test(CancellationToken cancellationToken)
    {
        const string before = """
            using System.Collections.Generic;
            using Microsoft.VisualStudio.TestTools.UnitTesting;

            namespace Shop;

            /// <summary>Checkout totals.</summary>
            [TestClass]
            public class CheckoutTests
            {
                [TestMethod]
                public void Total_multiplies_quantity_and_price()
                {
                    Assert.AreEqual(20, 2 * 10);
                }

                [DataTestMethod]
                [DataRow(2, 10, 20)]
                [DataRow(3, 5, 15, DisplayName = "Three at five")]
                public void Totals(int qty, int price, int expected)
                {
                    Assert.AreEqual(expected, qty * price);
                }

                [TestMethod]
                [Ignore("The sandbox is down")]
                [TestCategory("Slow")]
                public void Refunds() => Assert.IsTrue(true);
            }

            [TestClass]
            public class CountTests
            {
                public static IEnumerable<object[]> Quantities => [[1], [2]];

                [TestMethod]
                [DataRow(1)]
                public void Positive(int qty) => Assert.IsTrue(qty > 0);

                [TestMethod]
                [DynamicData(nameof(Quantities))]
                public void Counts(int qty) => Assert.IsTrue(qty > 0);
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using System.Collections.Generic;
            using Microsoft.VisualStudio.TestTools.UnitTesting;
            using VerificationGlue.Tests;

            namespace Shop;

            /// <summary>Checkout totals.</summary>
            public class CheckoutTests
            {
                [VerifyTest]
                public void Total_multiplies_quantity_and_price()
                {
                    Assert.AreEqual(20, 2 * 10);
                }

                [VerifyTest]
                [Row(2, 10, 20)]
                [Row(3, 5, 15, DisplayName = "Three at five")]
                public void Totals(int qty, int price, int expected)
                {
                    Assert.AreEqual(expected, qty * price);
                }

                [VerifyTest]
                [Skip("The sandbox is down")]
                [Trait("TestCategory", "Slow")]
                public void Refunds() => Assert.IsTrue(true);
            }

            [TestClass]
            public class CountTests
            {
                public static IEnumerable<object[]> Quantities => [[1], [2]];

                [VerifyTest]
                [Row(1)]
                public void Positive(int qty) => Assert.IsTrue(qty > 0);

                [TestMethod]
                [DynamicData(nameof(Quantities))]
                public void Counts(int qty) => Assert.IsTrue(qty > 0);
            }
            """,
            fixedSource);
        var remaining = Assert.Single(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
        Assert.Equal("VGT0023", remaining.Id);
        Assert.Equal("Counts", remaining.Location.SourceTree!.GetText(cancellationToken).ToString(remaining.Location.SourceSpan));
    }

    [VerifyTest]
    [Row("[TestMethod]", "[VerifyTest]")]
    [Row("[TestMethod()]", "[VerifyTest]")]
    [Row("[DataTestMethod]", "[VerifyTest]")]
    [Row("[TestMethodAttribute]", "[VerifyTest]")]
    [Row("[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod]", "[VerifyTest]")]
    [Row("[TestMethod]\n[DataRow(1)]\n[DataRow(2)]", "[VerifyTest]\n[Row(1)]\n[Row(2)]")]
    [Row("[TestMethod, DataRow(1), DataRow(2)]", "[VerifyTest, Row(1), Row(2)]")]
    [Row("[TestMethod]\n[DataRow(1, \"a\", null)]", "[VerifyTest]\n[Row(1, \"a\", null)]")]
    [Row("[TestMethod]\n[DataRow(data: 1)]", "[VerifyTest]\n[Row(1)]")]
    [Row("[TestMethod]\n[DataRow]", "[VerifyTest]\n[Row]")]
    [Row("[TestMethod]\n[DataRow(1, DisplayName = \"one\")]", "[VerifyTest]\n[Row(1, DisplayName = \"one\")]")]
    [Row("[TestMethod]\n[DataRow(1, IgnoreMessage = \"flaky\")]", "[VerifyTest]\n[Row(1, Skip = \"flaky\")]")]
    [Row("[TestMethod]\n[Ignore]", "[VerifyTest]\n[Skip(\"\")]")]
    [Row("[TestMethod]\n[Ignore(null)]", "[VerifyTest]\n[Skip(\"\")]")]
    [Row("[TestMethod]\n[Ignore(\"slow\")]", "[VerifyTest]\n[Skip(\"slow\")]")]
    [Row("[TestMethod]\n[Ignore(IgnoreMessage = \"slow\")]", "[VerifyTest]\n[Skip(\"slow\")]")]
    [Row("[TestMethod]\n[TestCategory(\"Slow\")]", "[VerifyTest]\n[Trait(\"TestCategory\", \"Slow\")]")]
    [Row("[TestMethod]\n[TestCategory(OrderTests.Speed)]", "[VerifyTest]\n[Trait(\"TestCategory\", OrderTests.Speed)]")]
    [Row("[TestMethod]\n[TestCategory(\"Slow\")]\n[TestCategory(\"Pay\")]", "[VerifyTest]\n[Trait(\"TestCategory\", \"Slow\")]\n[Trait(\"TestCategory\", \"Pay\")]")]
    [Row("[TestMethod]\n[Owner(\"Pay team\")]", "[VerifyTest]\n[Trait(\"Owner\", \"Pay team\")]")]
    [Row("[TestMethod]\n[Priority(1)]", "[VerifyTest]\n[Trait(\"Priority\", \"1\")]")]
    [Row("[TestMethod]\n[Priority(OrderTests.Level)]", "[VerifyTest]\n[Trait(\"Priority\", \"2\")]")]
    [Row("[TestMethod]\n[TestProperty(\"Area\", \"Pay\")]", "[VerifyTest]\n[Trait(\"Area\", \"Pay\")]")]
    [Row("[TestMethod]\n[Timeout(2000)]", "[VerifyTest]\n[TimeLimit(2000)]")]
    [Row("[TestMethod]\n[Timeout(2000, CooperativeCancellation = true)]", "[VerifyTest]\n[TimeLimit(2000)]")]
    [Row("[TestMethod]\n[Obsolete(\"Use the new total\")]", "[VerifyTest]\n[Obsolete(\"Use the new total\")]")]
    [Row("[TestMethod] [TestCategory(\"Slow\")]", "[VerifyTest] [Trait(\"TestCategory\", \"Slow\")]")]
    [Row("[TestMethod, TestCategory(\"Slow\"), Ignore]", "[VerifyTest, Trait(\"TestCategory\", \"Slow\"), Skip(\"\")]")]
    [Row("[TestMethod]\n[OSCondition(OperatingSystems.Linux)]", "[VerifyTest]\n[RunWhen<OnLinux>]")]
    [Row("[TestMethod]\n[OSCondition(OperatingSystems.Windows)]", "[VerifyTest]\n[RunWhen<OnWindows>]")]
    [Row("[TestMethod]\n[OSCondition(OperatingSystems.OSX)]", "[VerifyTest]\n[RunWhen<OnMacOS>]")]
    [Row("[TestMethod]\n[OSCondition(ConditionMode.Include, OperatingSystems.Linux)]", "[VerifyTest]\n[RunWhen<OnLinux>]")]
    [Row("[TestMethod]\n[OSCondition(operatingSystems: OperatingSystems.Linux, mode: ConditionMode.Include)]", "[VerifyTest]\n[RunWhen<OnLinux>]")]
    [Row("[TestMethod]\n[OSCondition(OperatingSystems.Windows, IgnoreMessage = \"Needs the registry\")]", "[VerifyTest]\n[RunWhen<OnWindows>(\"Needs the registry\")]")]
    [Row("[TestMethod]\n[OSCondition(OperatingSystems.Windows, IgnoreMessage = null)]", "[VerifyTest]\n[RunWhen<OnWindows>]")]
    [Row("[TestMethod, OSCondition(OperatingSystems.Linux)]", "[VerifyTest, RunWhen<OnLinux>]")]
    public async Task The_fix_writes_the_attributes_of_one_test(string attributes, string expected, CancellationToken cancellationToken)
    {
        var fixedSource = await AttributeFix.Fix(Test(attributes), cancellationToken);

        Assert.Equal(Fixed(expected), fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    [Row("[TestMethod]\n[DynamicData(nameof(OrderTests.Values))]")]
    [Row("[TestMethod]\n[DataRow(1)]\n[DynamicData(nameof(OrderTests.Values))]")]
    [Row("[TestMethod]\n[DataSource(\"Orders\")]")]
    [Row("[TestMethod]\n[Retry(2)]")]
    [Row("[TestMethod]\n[DoNotParallelize]")]
    [Row("[TestMethod(DisplayName = \"Totals one order\")]")]
    [Row("[TestMethod(\"Orders.cs\")]")]
    [Row("[TestMethod(UnfoldingStrategy = TestDataSourceUnfoldingStrategy.Fold)]")]
    [Row("[TestMethod]\n[DataRow(1, ArgumentsDisplayName = \"one\")]")]
    [Row("[TestMethod]\n[DataRow(1, UnfoldingStrategy = TestDataSourceUnfoldingStrategy.Fold)]")]
    [Row("[TestMethod]\n[DataRow(new[] { \"a\", \"b\" })]")]
    [Row("[TestMethod]\n[DataRow(new object[] { 1, 2 })]")]
    [Row("[TestMethod]\n[Timeout(0)]")]
    [Row("[TestMethod]\n[Timeout(-1)]")]
    [Row("[STATestMethod]")]
    [Row("[TestMethod]\n[OSCondition(OperatingSystems.Linux | OperatingSystems.OSX)]")]
    [Row("[TestMethod]\n[OSCondition(OperatingSystems.FreeBSD)]")]
    [Row("[TestMethod]\n[OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]")]
    public async Task A_test_with_an_attribute_the_map_cannot_rewrite_gets_no_fix(string attributes, CancellationToken cancellationToken)
    {
        var source = Test(attributes);
        var document = AttributeFix.Document(source);
        var diagnostic = Assert.Single(await AttributeFix.Diagnostics(document, cancellationToken));

        Assert.Empty(await AttributeFix.Actions(document, diagnostic, cancellationToken));
        Assert.Equal(source, await AttributeFix.FixAll(source, cancellationToken));
    }

    [VerifyTest]
    [Row("[TestClass]", "[TestInitialize]\npublic void Setup() { }", "")]
    [Row("[TestClass]", "[TestCleanup]\npublic void Cleanup() { }", "")]
    [Row("[TestClass]", "[ClassInitialize]\npublic static void Start(TestContext context) { }", "")]
    [Row("[TestClass]", "[ClassCleanup]\npublic static void Stop() { }", "")]
    [Row("[TestClass]", "[AssemblyInitialize]\npublic static void Begin(TestContext context) { }", "")]
    [Row("[TestClass]", "[AssemblyCleanup]\npublic static void End() { }", "")]
    [Row("[TestClass]", "public TestContext TestContext { get; set; } = null!;", "")]
    [Row("[TestClass]", "public TestContext? TestContext { get; set; }", "")]
    [Row("[TestClass]", "private readonly TestContext? context;", "")]
    [Row("[TestClass]", "public OrderTests(TestContext context) { }", "")]
    [Row("[TestClass]", "", "[TestInitialize]\npublic void Setup() { }")]
    [Row("[TestClass]", "", "public TestContext TestContext { get; set; } = null!;")]
    [Row("[TestClass]\n[Ignore]", "", "")]
    [Row("[TestClass]\n[TestCategory(\"Slow\")]", "", "")]
    [Row("[TestClass]\n[DoNotParallelize]", "", "")]
    [Row("[TestClass]\n[OSCondition(OperatingSystems.Linux)]", "", "")]
    [Row("[STATestClass]", "", "")]
    public async Task A_test_whose_class_has_setup_a_TestContext_or_a_class_attribute_of_MSTest_gets_no_fix(
        string classAttributes, string member, string baseMember, CancellationToken cancellationToken)
    {
        var source = $$"""
            using Microsoft.VisualStudio.TestTools.UnitTesting;

            namespace Shop;

            public class OrderTestsBase
            {
                {{baseMember.Replace("\n", "\n    ")}}
            }

            {{classAttributes}}
            public class OrderTests : OrderTestsBase
            {
                {{member.Replace("\n", "\n    ")}}

                [TestMethod]
                public void Totals() { }
            }
            """;
        var document = AttributeFix.Document(source);
        var diagnostic = Assert.Single(await AttributeFix.Diagnostics(document, cancellationToken));

        Assert.Empty(await AttributeFix.Actions(document, diagnostic, cancellationToken));
        Assert.Equal(source, await AttributeFix.FixAll(source, cancellationToken));
    }

    [VerifyTest]
    [Row("[TestClass]\n", "")]
    [Row("[TestClass] ", "")]
    [Row("[TestClass()]\n", "")]
    [Row("[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]\n", "")]
    [Row("[TestClass, Obsolete]\n", "[Obsolete]\n")]
    [Row("[Obsolete, TestClass]\n", "[Obsolete]\n")]
    [Row("[Obsolete]\n[TestClass]\n", "[Obsolete]\n")]
    [Row("[TestClass]\n[Obsolete]\n", "[Obsolete]\n")]
    [Row("/// <summary>Orders.</summary>\n[TestClass]\n", "/// <summary>Orders.</summary>\n")]
    [Row("", "")]
    public async Task The_fix_removes_TestClass_when_no_other_member_has_an_MSTest_attribute(string classAttributes, string expected, CancellationToken cancellationToken)
    {
        const string template = """
            using System;
            using Microsoft.VisualStudio.TestTools.UnitTesting;

            namespace Shop;

            {0}public class OrderTests
            {{
                [TestMethod]
                public void Totals() {{ }}
            }}
            """;

        var fixedSource = await AttributeFix.FixAll(string.Format(template, classAttributes), cancellationToken);

        Assert.Equal(
            string.Format(template, expected)
                .Replace("using Microsoft.VisualStudio.TestTools.UnitTesting;", "using VerificationGlue.Tests;")
                .Replace("[TestMethod]", "[VerifyTest]"),
            fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(AttributeFix.Document(fixedSource), cancellationToken));
    }

    /// <summary>
    /// <c>OperatingSystems</c> in the <c>[OSCondition]</c> that the fix writes as <c>[RunWhen]</c> does not keep the using
    /// directive of MSTest, and <c>Assert</c> in another file does not either. The test runs on Linux alone, as it did.
    /// </summary>
    [VerifyTest]
    public async Task The_fix_writes_OSCondition_as_RunWhen_and_removes_the_MSTest_using(CancellationToken cancellationToken)
    {
        const string before = """
            using Microsoft.VisualStudio.TestTools.UnitTesting;

            namespace Shop;

            [TestClass]
            public class FileTests
            {
                [TestMethod]
                [OSCondition(OperatingSystems.Linux)]
                [TestCategory("Files")]
                public void Reads_a_symlink() { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using VerificationGlue.Tests;

            namespace Shop;

            public class FileTests
            {
                [VerifyTest]
                [RunWhen<OnLinux>]
                [Trait("TestCategory", "Files")]
                public void Reads_a_symlink() { }
            }
            """,
            fixedSource);
        var document = AttributeFix.Document(fixedSource);
        Assert.Empty(await AttributeFix.Diagnostics(document, cancellationToken));
        Assert.Empty(await AttributeFix.TestDiagnostics(document, cancellationToken));
        Assert.Contains("Runs only when OnLinux is true.", await AttributeFix.Generated(fixedSource, cancellationToken), StringComparison.Ordinal);
    }

    [VerifyTest]
    public async Task The_fix_of_one_test_keeps_TestClass_and_the_using_for_another_test(CancellationToken cancellationToken)
    {
        const string before = """
            using Microsoft.VisualStudio.TestTools.UnitTesting;

            [TestClass]
            public class OrderTests
            {
                [TestMethod]
                public void Totals() { }

                [TestMethod]
                public void Ships() { }
            }
            """;

        var document = AttributeFix.Document(before);
        var diagnostics = await AttributeFix.Diagnostics(document, cancellationToken);
        var fixedSource = await AttributeFix.Apply(document, diagnostics.Single(diagnostic => diagnostic.GetMessage().StartsWith("'Totals'", StringComparison.Ordinal)), cancellationToken);

        Assert.Equal(
            """
            using Microsoft.VisualStudio.TestTools.UnitTesting;
            using VerificationGlue.Tests;

            [TestClass]
            public class OrderTests
            {
                [VerifyTest]
                public void Totals() { }

                [TestMethod]
                public void Ships() { }
            }
            """,
            fixedSource);
    }

    [VerifyTest]
    public async Task The_fix_keeps_TestClass_when_another_part_of_the_class_keeps_an_MSTest_test(CancellationToken cancellationToken)
    {
        const string before = """
            using Microsoft.VisualStudio.TestTools.UnitTesting;

            [TestClass]
            public partial class OrderTests
            {
                [TestMethod]
                public void Totals() { }
            }

            public partial class OrderTests
            {
                public static System.Collections.Generic.IEnumerable<object[]> Values => [[1]];

                [TestMethod]
                [DynamicData(nameof(Values))]
                public void Counts(int value) { }
            }
            """;

        var fixedSource = await AttributeFix.FixAll(before, cancellationToken);

        Assert.Equal(
            """
            using Microsoft.VisualStudio.TestTools.UnitTesting;
            using VerificationGlue.Tests;

            [TestClass]
            public partial class OrderTests
            {
                [VerifyTest]
                public void Totals() { }
            }

            public partial class OrderTests
            {
                public static System.Collections.Generic.IEnumerable<object[]> Values => [[1]];

                [TestMethod]
                [DynamicData(nameof(Values))]
                public void Counts(int value) { }
            }
            """,
            fixedSource);
    }

    private static string Test(string attributes) => $$"""
        using System;
        using Microsoft.VisualStudio.TestTools.UnitTesting;

        namespace Shop;

        [TestClass]
        public class OrderTests
        {
            public const string Speed = "Speed";

            public const int Level = 2;

            public static System.Collections.Generic.IEnumerable<object[]> Values => [[1]];

            {{attributes.Replace("\n", "\n    ")}}
            public void Totals(int value)
            {
            }
        }
        """;

    private static string Fixed(string attributes) =>
        Test(attributes)
            .Replace("using System;\nusing Microsoft.VisualStudio.TestTools.UnitTesting;\n", "using System;\nusing VerificationGlue.Tests;\n")
            .Replace("[TestClass]\n", "");
}

/// <summary>Stubs of the MSTest.TestFramework 4 types that the specs use, with MSTest's names, constructors and properties.</summary>
internal static class MSTestStubs
{
    public const string Source = """
        #nullable enable
        namespace Microsoft.VisualStudio.TestTools.UnitTesting
        {
            using System;
            using System.Runtime.CompilerServices;

            [AttributeUsage(AttributeTargets.Class, Inherited = true)]
            public class TestClassAttribute : Attribute { }

            public class STATestClassAttribute : TestClassAttribute { }

            public enum TestDataSourceUnfoldingStrategy { Auto, Unfold, Fold }

            [AttributeUsage(AttributeTargets.Method)]
            public class TestMethodAttribute : Attribute
            {
                public TestMethodAttribute([CallerFilePath] string callerFilePath = "", [CallerLineNumber] int callerLineNumber = -1) { }
                public string? DisplayName { get; set; }
                public TestDataSourceUnfoldingStrategy UnfoldingStrategy { get; set; }
            }

            public class DataTestMethodAttribute : TestMethodAttribute
            {
                public DataTestMethodAttribute([CallerFilePath] string callerFilePath = "", [CallerLineNumber] int callerLineNumber = -1) { }
            }

            public class STATestMethodAttribute : TestMethodAttribute { }

            [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
            public class DataRowAttribute : Attribute
            {
                public DataRowAttribute() { }
                public DataRowAttribute(object? data) { }
                public DataRowAttribute(string?[]? stringArrayData) { }
                public DataRowAttribute(params object?[]? data) { }
                public string? DisplayName { get; set; }
                public string? ArgumentsDisplayName { get; set; }
                public string? IgnoreMessage { get; set; }
                public TestDataSourceUnfoldingStrategy UnfoldingStrategy { get; set; }
            }

            [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
            public sealed class DynamicDataAttribute : Attribute
            {
                public DynamicDataAttribute(string dynamicDataSourceName) { }
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class DataSourceAttribute : Attribute
            {
                public DataSourceAttribute(string dataSourceSettingName) { }
            }

            public abstract class ConditionBaseAttribute : Attribute
            {
                public string? IgnoreMessage { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
            public sealed class IgnoreAttribute : ConditionBaseAttribute
            {
                public IgnoreAttribute() { }
                public IgnoreAttribute(string? message) { }
            }

            public enum ConditionMode { Include, Exclude }

            [Flags]
            public enum OperatingSystems { Linux = 1, OSX = 2, Windows = 4, FreeBSD = 8 }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
            public sealed class OSConditionAttribute : ConditionBaseAttribute
            {
                public OSConditionAttribute(OperatingSystems operatingSystems) { }
                public OSConditionAttribute(ConditionMode mode, OperatingSystems operatingSystems) { }
            }

            public abstract class TestCategoryBaseAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Assembly, AllowMultiple = true)]
            public sealed class TestCategoryAttribute : TestCategoryBaseAttribute
            {
                public TestCategoryAttribute(string testCategory) { }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
            public class TestPropertyAttribute : Attribute
            {
                public TestPropertyAttribute(string name, string value) { }
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class OwnerAttribute : TestPropertyAttribute
            {
                public OwnerAttribute(string owner) : base("Owner", owner) { }
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class PriorityAttribute : TestPropertyAttribute
            {
                public PriorityAttribute(int priority) : base("Priority", priority.ToString()) { }
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class TimeoutAttribute : Attribute
            {
                public TimeoutAttribute(int timeout) { }
                public bool CooperativeCancellation { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public sealed class RetryAttribute : Attribute
            {
                public RetryAttribute(int maxRetryAttempts) { }
            }

            [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
            public sealed class DoNotParallelizeAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class TestInitializeAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class TestCleanupAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class ClassInitializeAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class ClassCleanupAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class AssemblyInitializeAttribute : Attribute { }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class AssemblyCleanupAttribute : Attribute { }

            public abstract class TestContext { }

            public static class Assert
            {
                public static void AreEqual<T>(T expected, T actual) { }
                public static void IsTrue(bool condition) { }
            }
        }
        """;
}
