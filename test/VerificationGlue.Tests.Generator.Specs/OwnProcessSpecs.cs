namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[OwnProcess]</c> on a method, its class or a base class marks each test the method registers,
/// including each literal row and each row a source gives at discovery. A test without it is not marked.
/// </summary>
public class OwnProcessSpecs
{
    private const string Source = """
        using VerificationGlue.Tests;

        namespace Shop;

        public partial class OrderTests
        {
            [VerifyTest]
            public void Totals() { }

            [VerifyTest]
            [OwnProcess]
            public void Sets_the_region() { }

            [VerifyTest]
            [OwnProcess]
            [Row(1)]
            [Row(2)]
            public void Ships(int quantity) { }

            [VerifyTest]
            [OwnProcess]
            [RowSource(nameof(Regions))]
            public void Bills(string region) { }

            public static IEnumerable<string> Regions() => ["eu", "us"];
        }

        [OwnProcess]
        public partial class CacheTests
        {
            [VerifyTest]
            public void Clears() { }
        }

        public partial class RegionCacheTests : CacheTests
        {
        }
        """;

    [VerifyTest]
    public void OwnProcess_on_the_method_or_a_class_marks_each_test_and_row()
    {
        var tests = Registrations.OwnProcess(Source)
            .Select(test => (Method: test.Uid.Split('#')[0], test.OwnProcess))
            .OrderBy(test => test.Method, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                ("Shop.CacheTests.Clears()", true),
                ("Shop.OrderTests.Bills(System.String)", true),
                ("Shop.OrderTests.Bills(System.String)", true),
                ("Shop.OrderTests.Sets_the_region()", true),
                ("Shop.OrderTests.Ships(System.Int32)", true),
                ("Shop.OrderTests.Ships(System.Int32)", true),
                ("Shop.OrderTests.Totals()", false),
                ("Shop.RegionCacheTests.Clears()", true),
            ],
            tests);
    }
}
