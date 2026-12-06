using VerificationGlue;
using VerificationGlue.Fluent;

namespace Messages;

/// <summary><c>[VerifyHelper]</c> methods, whose failures name each line that called them.</summary>
public static class HelperMessages
{
    #region message-helper-direct
    public static void Direct()
    {
        var order = new Order(7, 35, "standard");
        VerifyTotal(order, 40);
    }

    [VerifyHelper]
    internal static void VerifyTotal(Order order, int expected)
    {
        order.Total.Should().Be(expected);
    }
    #endregion

    #region message-helper-nested
    public static void Nested() => VerifyOrder(new Order(7, 35, "standard"));

    [VerifyHelper]
    internal static void VerifyOrder(Order order)
    {
        order.Id.Should().BePositive();
        VerifyTotal(order, 40);
    }
    #endregion

    #region message-helper-async
    public static async Task Async() => await VerifySavedAsync(new Order(7, 35, "standard"));

    [VerifyHelper]
    internal static async Task VerifySavedAsync(Order order)
    {
        await Task.Yield();
        order.Shipping.Should().Be("express");
    }
    #endregion

    #region message-helper-lambda
    public static void Lambda()
    {
        List<Order> orders = [new(7, 40, "standard"), new(8, 35, "standard")];
        orders.ForEach(order => VerifyTotal(order, 40));
    }
    #endregion
}
