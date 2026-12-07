using VerificationGlue;
using VerificationGlue.Fluent;

namespace Messages;

/// <summary>Fluent checks. Each failure gives both values, the file and the line, with no generated code.</summary>
public static class FluentMessages
{
    public static void Value()
    {
        var order = new Order(7, 27, "standard");
        #region message-fluent-value
        order.Total.Should().Be(30, "a refund restores the total");
        #endregion
    }

    public static void Relation()
    {
        var order = new Order(7, 27, "standard");
        #region message-fluent-relation
        order.Total.Should().BeInRange(30, 50);
        #endregion
    }

    public static void Approximately()
    {
        var rate = 0.205;
        #region message-fluent-approximately
        rate.Should().BeApproximately(0.2, 0.001);
        #endregion
    }

    public static void Text()
    {
        var order = new Order(7, 27, "standard");
        #region message-fluent-string
        order.Shipping.Should().Be("standart");
        #endregion
    }

    public static void Null()
    {
        Order? order = null;
        #region message-fluent-null
        order.Should().NotBeNull();
        #endregion
    }

    public static void OfType()
    {
        object item = new Cart();
        #region message-fluent-type
        item.Should().BeOfType<Order>();
        #endregion
    }

    public static void Sequence()
    {
        var order = new Order(7, 30, "standard");
        #region message-fluent-equal
        order.Lines.Should().Equal([10, 25]);
        #endregion
    }

    public static void Key()
    {
        var stock = new Dictionary<string, int> { ["A-1"] = 4, ["B-2"] = 0 };
        #region message-fluent-key
        stock.Should().ContainKey("C-3");
        #endregion
    }

    public static void Thrown()
    {
        var order = new Order(7, 30, "standard");
        #region message-fluent-throw
        Action refund = () => throw new InvalidOperationException($"Order {order.Id} has no line 9.");
        refund.Should().Throw<ArgumentOutOfRangeException>();
        #endregion
    }

    public static void Message()
    {
        #region message-fluent-with-message
        Action refund = () => throw new ArgumentOutOfRangeException("line", "Line 9 is not on the order.");
        refund.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*quantity*");
        #endregion
    }

    public static void Scope()
    {
        #region check-fluent-scope
        var order = new Order(7, 30, "standard");

        using (VerifyScope.Begin())
        {
            order.Total.Should().Be(40);
            order.Shipping.Should().Be("express");
            order.Lines.Should().HaveCount(2);
        }
        #endregion
    }

    public static void Condition()
    {
        var order = new Order(7, 30, "standard");
        #region message-fluent-be-true
        order.Shipping.Equals("EXPRESS", StringComparison.OrdinalIgnoreCase).Should().BeTrue();
        #endregion
    }

    public static void BecauseArguments()
    {
        var order = new Order(7, 30, "standard");
        #region message-fluent-because-args
        order.Total.Should().Be(40, "order {0} has the wrong total", order.Id);
        #endregion
    }

    public static void Predicate()
    {
        var order = new Order(7, 30, "standard");
        #region message-fluent-only-contain
        order.Lines.Should().OnlyContain(line => line < 15);
        #endregion
    }
}
