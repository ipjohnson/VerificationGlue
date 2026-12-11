using System.ComponentModel.DataAnnotations;
using VerificationGlue.Data;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace GeneratedData;

public partial class OrderTests
{
    #region generate-parameter
    [VerifyTest]
    public void A_receipt_names_the_customer([Generate] Order order)
    {
        var receipt = Receipt.For(order);

        receipt.Should().Contain(order.Customer.Name);
    }
    #endregion

    #region generate-a
    [VerifyTest]
    public void A_merged_order_keeps_every_line([Generate] Order order)
    {
        var other = Generate.A<Order>();

        var merged = OrderBook.Merge(order, other);

        merged.Lines.Should().HaveCount(order.Lines.Count + other.Lines.Count);
    }
    #endregion

    #region generate-where-is
    [VerifyTest]
    public void An_order_of_100_ships_free()
    {
        var order = Generate.A<Order>(o => o
            .Where(t => t.Lines).Count(1)
            .Where(t => t.Lines[0].Quantity).Is(1)
            .Where(t => t.Lines[0].Price).Is(100m));

        Shipping.Cost(order).Should().Be(0m);
    }
    #endregion

    #region generate-where-between
    [VerifyTest]
    public void An_order_under_100_pays_the_flat_rate()
    {
        var order = Generate.A<Order>(o => o
            .Where(t => t.Lines).Count(1)
            .Where(t => t.Lines[0].Quantity).Is(1)
            .Where(t => t.Lines[0].Price).Between(1m, 99.99m));

        Shipping.Cost(order).Should().Be(Shipping.FlatRate);
    }
    #endregion

    #region generate-shared
    [VerifyTest]
    public void A_receipt_goes_to_the_customer_who_ordered([Generate(Shared = true)] Customer customer, [Generate] Order order)
    {
        var receipt = Receipt.For(order);

        receipt.Should().Contain(customer.Email);
    }
    #endregion

    #region generate-seed
    [VerifyTest]
    [Seed(81723)]
    public void A_merged_order_keeps_the_first_customer([Generate] Order order)
    {
        var merged = OrderBook.Merge(order, Generate.A<Order>());

        merged.Customer.Should().BeSameAs(order.Customer);
    }
    #endregion

    #region generate-invalid
    [VerifyTest]
    public void A_line_that_breaks_a_range_fails_validation()
    {
        var line = Generate.A<OrderLine>(Validity.Invalid);
        var order = Generate.A<Order>(o => o.Where(t => t.Lines[0].Quantity).Breaks(Rule.Range));

        IsValid(line).Should().BeFalse();
        IsValid(order.Lines[0]).Should().BeFalse();
    }

    private static bool IsValid(object value) =>
        Validator.TryValidateObject(value, new ValidationContext(value), null, validateAllProperties: true);
    #endregion
}
