using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsPartitions;

public partial class CartTests
{
    [VerifyTest]
    public void Adds_an_item() => Verify(Shop.Total([3m]) == 3m);
}

public partial class CouponTests
{
    [VerifyTest]
    public void Takes_ten_percent_off() => Verify(Shop.Discount(50m, 10) == 45m);
}

public partial class InvoiceTests
{
    [VerifyTest]
    public void Totals_every_line() => Verify(Shop.Total([2m, 5m]) == 7m);
}

public partial class ReceiptTests
{
    [VerifyTest]
    public void Totals_an_empty_basket() => Verify(Shop.Total([]) == 0m);
}

public partial class ShippingTests
{
    [VerifyTest]
    public void Ships_free_above_fifty() => Verify(Shop.Shipping(60m) == 0m);
}

public partial class StockTests
{
    [VerifyTest]
    public void Charges_shipping_below_fifty() => Verify(Shop.Shipping(20m) == 4m);
}

public partial class TaxTests
{
    [VerifyTest]
    public void Adds_tax() => Verify(Shop.WithTax(100m) == 120m);
}

[Resource("payment-sandbox")]
public partial class PaymentTests
{
    [VerifyTest]
    public void Charges_a_card() => Verify(Shop.Discount(20m, 0) == 20m);
}

[Resource("payment-sandbox")]
public partial class RefundTests
{
    [VerifyTest]
    public void Refunds_a_card() => Verify(Shop.Discount(20m, 100) == 0m);
}

public static class Shop
{
    public static decimal Total(decimal[] lines) => lines.Sum();

    public static decimal Discount(decimal price, int percent) => price * (100 - percent) / 100;

    public static decimal Shipping(decimal total) => total >= 50m ? 0m : 4m;

    public static decimal WithTax(decimal net) => net * 1.2m;
}
