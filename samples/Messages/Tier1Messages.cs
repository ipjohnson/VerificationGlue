using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary>
/// Tier 1: methods without <c>[Verify]</c>. Each call runs the library method, which reports the
/// source text, the file and the line that the compiler passes it.
/// </summary>
public static class Tier1Messages
{
    public static void Equal()
    {
        var order = new Order(7, 30, "standard");
        #region message-tier1-equal
        Verify(order.Total == 40);
        #endregion
    }

    public static void NotNull()
    {
        Order? order = null;
        #region message-tier1-not-null
        Verify(order is not null);
        #endregion
    }

    public static void Relational()
    {
        var order = new Order(7, 30, "standard");
        #region message-tier1-relational
        Verify(order.Total >= 50);
        #endregion
    }

    public static void BoolCall()
    {
        var order = new Order(7, 30, "standard");
        #region message-tier1-bool-call
        Verify(order.Shipping.StartsWith("express"));
        #endregion
    }

    public static void Pattern()
    {
        object order = new Order(7, 30, "standard");
        #region message-tier1-pattern
        Verify(order is Order { Total: > 50 });
        #endregion
    }

    public static void WithMessage()
    {
        var order = new Order(7, 30, "standard");
        #region message-tier1-with-message
        Verify(order.Total == 40, $"order {order.Id} has the wrong total");
        #endregion
    }

    public static void Throws()
    {
        #region message-tier1-throws
        Throws<InvalidOperationException>(() => new Cart().Add(1));
        #endregion
    }

    public static void ThrowsExactly()
    {
        #region message-tier1-throws-exactly
        ThrowsExactly<ArgumentException>(() => throw new ArgumentNullException("item"));
        #endregion
    }
}
