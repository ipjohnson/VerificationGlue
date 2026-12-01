namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[Explicit]</c> on a method or its class marks each test the method registers, including each literal
/// row and each row a source gives at discovery. A test without it is not explicit.
/// </summary>
public class ExplicitSpecs
{
    private const string Source = """
        using VerificationGlue.Tests;

        namespace Shop;

        public partial class OrderTests
        {
            [VerifyTest]
            public void Totals() { }

            [VerifyTest]
            [Explicit]
            public void Seeds() { }

            [VerifyTest]
            [Explicit]
            [Row(1)]
            [Row(2)]
            public void Ships(int quantity) { }

            [VerifyTest]
            [Explicit]
            [RowSource(nameof(Regions))]
            public void Bills(string region) { }

            public static IEnumerable<string> Regions() => ["eu", "us"];
        }

        [Explicit]
        public partial class IndexTests
        {
            [VerifyTest]
            public void Rebuilds() { }
        }
        """;

    [VerifyTest]
    public void Explicit_on_the_method_or_the_class_marks_each_test_and_row()
    {
        var tests = Registrations.Explicit(Source)
            .Select(test => (Method: test.Uid.Split('#')[0], test.IsExplicit))
            .OrderBy(test => test.Method, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                ("Shop.IndexTests.Rebuilds()", true),
                ("Shop.OrderTests.Bills(System.String)", true),
                ("Shop.OrderTests.Bills(System.String)", true),
                ("Shop.OrderTests.Seeds()", true),
                ("Shop.OrderTests.Ships(System.Int32)", true),
                ("Shop.OrderTests.Ships(System.Int32)", true),
                ("Shop.OrderTests.Totals()", false),
            ],
            tests);
    }
}
