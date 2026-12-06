using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary>
/// <c>Single</c>, <c>Is</c>, <c>IsExactly</c> and <c>NotNull</c>, which return the value they checked.
/// </summary>
public static class ValueMessages
{
    public static void SingleItem()
    {
        var order = new Order(7, 30, "standard");
        #region message-single
        var line = Single(order.Lines);
        #endregion
    }

    public static void SingleMatch()
    {
        Order[] orders = [new(7, 30, "standard"), new(8, 45, "express")];
        #region message-single-match
        var order = Single(orders, o => o.Total > 50);
        #endregion
    }

    public static void IsType()
    {
        object item = new Cart();
        #region message-is
        var order = Is<Order>(item);
        #endregion
    }

    public static void IsExactlyType()
    {
        object error = new ArgumentNullException("item");
        #region message-is-exactly
        var argument = IsExactly<ArgumentException>(error);
        #endregion
    }

    public static void NotNullValue()
    {
        Order? order = null;
        #region message-not-null-value
        var found = NotNull(order);
        #endregion
    }
}
