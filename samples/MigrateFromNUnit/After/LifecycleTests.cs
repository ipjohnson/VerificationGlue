using Checkout;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace MigrateFromNUnit;

#region migrate-from-nunit-setup-after
public partial class ReceiptTests
{
    private readonly Receipts _receipts;

    public ReceiptTests() => _receipts = new Receipts();

    [VerifyTest]
    public async Task Prints_the_total(ITestOutput output, CancellationToken cancellationToken)
    {
        var receipt = await _receipts.PrintAsync(20, cancellationToken);

        output.WriteLine(receipt);
        receipt.Should().Be("Total: 20");
    }
}
#endregion

#region migrate-from-nunit-async-setup-after
public sealed partial class PriceListTests : IAsyncInitializer, IAsyncDisposable
{
    private PriceList _prices = null!;

    public async ValueTask InitializeAsync() => _prices = await PriceList.LoadAsync();

    public ValueTask DisposeAsync() => _prices.DisposeAsync();

    [VerifyTest]
    public void Pen_costs_two()
    {
        _prices["pen"].Should().Be(2);
    }
}
#endregion

#region migrate-from-nunit-one-time-setup-after
/// <summary>The prices that the tests of a class share. The class scope starts it before its first test and disposes it after its last.</summary>
public sealed class LoadedPrices : ITestFixture<LoadedPrices>
{
    private LoadedPrices(PriceList prices) => Prices = prices;

    public PriceList Prices { get; }

    public static async ValueTask<LoadedPrices> StartAsync(TestFixtureContext context) => new(await PriceList.LoadAsync());

    public ValueTask DisposeAsync() => Prices.DisposeAsync();
}

[Fixture<LoadedPrices>]
public partial class CatalogTests
{
    [VerifyTest]
    public void Pen_costs_two(LoadedPrices loaded)
    {
        loaded.Prices["pen"].Should().Be(2);
    }

    [VerifyTest]
    public void Ink_costs_five(LoadedPrices loaded)
    {
        loaded.Prices["ink"].Should().Be(5);
    }
}
#endregion
