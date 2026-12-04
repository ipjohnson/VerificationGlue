using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

[Container<FixtureBootstrap>]
public partial class RowTests
{
    [VerifyTest]
    [Row(2, 10)]
    [Row(3, 5)]
    public void Totals(int qty, int price, Database database)
    {
        Log.Write($"Totals({qty}, {price}) used database {database.Id}");
        Verify(qty * price > 0);
    }
}

/// <summary>Rows with their own display name, skip reason and traits. Each row that runs logs "{method}({values}) ran".</summary>
public partial class RowMetadataTests
{
    [VerifyTest]
    [Row(2, 10, DisplayName = "a small order", Traits = new[] { "Size=Small" })]
    [Row(0, 10, Skip = "zero quantity is not decided yet")]
    [Row(5, 10, Traits = new[] { "Size=Large" })]
    public void Prices(int quantity, int price)
    {
        Log.Write($"Prices({quantity}, {price}) ran");
        Verify(quantity > 0);
    }

    [VerifyTest]
    [Regions]
    public void Ships(string region)
    {
        Log.Write($"Ships({region}) ran");
        Verify(region != "mars");
    }
}

/// <summary>Source rows for <see cref="RowMetadataTests.Ships"/>, one with each kind of row metadata.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RegionsAttribute : Attribute, ITestDataSource
{
    public async IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context)
    {
        await Task.Yield();
        yield return new TestRow("eu") { DisplayName = "ships to Europe" };
        yield return new TestRow("mars") { Skip = "no route to mars yet" };
        yield return new TestRow("us") { Traits = [new("Size", "Large")] };
    }
}

public sealed class ShoutingNameFormatter : ITestNameFormatter
{
    public static string Format(in TestNameContext context) =>
        context.MethodName.ToUpperInvariant() + " " + string.Join(" ", context.Arguments);
}

[NameFormatter<ShoutingNameFormatter>]
public partial class FormattedRowTests
{
    [VerifyTest]
    [Row("gift")]
    public void Wraps(string label) => Verify(label == "gift");
}
