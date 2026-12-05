using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace TestsPartitions;

public partial class CartTests
{
    [VerifyTest]
    public void Adds_an_item() => Shop.Total([3m]).Should().Be(3m);
}

public partial class CouponTests
{
    [VerifyTest]
    public void Takes_ten_percent_off() => Shop.Discount(50m, 10).Should().Be(45m);
}

public partial class InvoiceTests
{
    [VerifyTest]
    public void Totals_every_line() => Shop.Total([2m, 5m]).Should().Be(7m);
}

public partial class ReceiptTests
{
    [VerifyTest]
    public void Totals_an_empty_basket() => Shop.Total([]).Should().Be(0m);
}

public partial class ShippingTests
{
    [VerifyTest]
    public void Ships_free_above_fifty() => Shop.Shipping(60m).Should().Be(0m);
}

public partial class StockTests
{
    [VerifyTest]
    public void Charges_shipping_below_fifty() => Shop.Shipping(20m).Should().Be(4m);
}

public partial class TaxTests
{
    [VerifyTest]
    public void Adds_tax() => Shop.WithTax(100m).Should().Be(120m);
}

[Resource("payment-sandbox")]
public partial class PaymentTests
{
    [VerifyTest]
    public void Charges_a_card() => Shop.Discount(20m, 0).Should().Be(20m);
}

[Resource("payment-sandbox")]
public partial class RefundTests
{
    [VerifyTest]
    public void Refunds_a_card() => Shop.Discount(20m, 100).Should().Be(0m);
}

public static class Shop
{
    public static decimal Total(decimal[] lines) => lines.Sum();

    public static decimal Discount(decimal price, int percent) => price * (100 - percent) / 100;

    public static decimal Shipping(decimal total) => total >= 50m ? 0m : 4m;

    public static decimal WithTax(decimal net) => net * 1.2m;
}
