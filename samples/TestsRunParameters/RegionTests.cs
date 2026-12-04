using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Shop.Tests;

public static class Prices
{
    public static string CurrencyOf(string region) => region == "eu" ? "EUR" : "USD";

    public static decimal WithVat(decimal net) => net * 1.2m;
}

#region run-parameters-context
public partial class RegionTests
{
    [VerifyTest]
    public void Prices_in_the_region_of_the_run(TestContext context)
    {
        var region = context.RunParameters.GetValueOrDefault("region", "us");

        Console.WriteLine($"Prices in {region}");
        Verify(Prices.CurrencyOf(region) is "EUR" or "USD");
    }
}
#endregion

#region run-parameters-attribute
public partial class CheckoutTests
{
    [VerifyTest]
    public void Charges_in_the_currency_of_the_region([RunParameter("region")] string region = "us")
    {
        Console.WriteLine($"Charges in {Prices.CurrencyOf(region)}");
        Verify(Prices.CurrencyOf(region).Length == 3);
    }
}
#endregion

#region run-parameters-condition
public sealed class InEurope() : RunParameterCondition("region", "eu");

public partial class VatTests
{
    [VerifyTest]
    [SkipWhen<Not<InEurope>>("VAT applies only in the eu region.")]
    public void Adds_vat() => Verify(Prices.WithVat(100m) == 120m);
}
#endregion

#region run-parameters-fixture
public sealed class ShopEndpoint : ITestFixture<ShopEndpoint>
{
    private ShopEndpoint(Uri address) => Address = address;

    public Uri Address { get; }

    public static ValueTask<ShopEndpoint> StartAsync(TestFixtureContext context) =>
        new(new ShopEndpoint(new Uri(TestRun.Parameters.GetValueOrDefault("shop-url", "http://localhost:5000"))));

    public ValueTask DisposeAsync() => default;
}

[Fixture<ShopEndpoint>]
public partial class EndpointTests
{
    [VerifyTest]
    public void Calls_the_shop_that_the_run_names(ShopEndpoint shop)
    {
        Console.WriteLine($"Calls {shop.Address}");
        Verify(shop.Address.IsAbsoluteUri);
    }
}
#endregion

#region run-parameters-own-process
public partial class IsolatedRegionTests
{
    [VerifyTest]
    [OwnProcess]
    public void Reads_the_region_in_its_own_process([RunParameter("region")] string region = "us") =>
        Console.WriteLine($"Process {Environment.ProcessId} reads {region}");
}
#endregion
