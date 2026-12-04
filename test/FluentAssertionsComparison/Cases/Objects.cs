namespace FluentAssertionsComparison.Cases;

[Area("Any value", 1)]
public static class Objects
{
    [Case("Be and NotBe compare with Equals")]
    public static void Be_compares_with_equals(Observations observe)
    {
        var order = new Order(7, "open");

        observe.Check("order.Should().Be(new Order(7, \"open\"))", () => order.Should().Be(new Order(7, "open")));
        observe.Check("order.Should().Be(new Order(8, \"open\"))", () => order.Should().Be(new Order(8, "open")));
        observe.Check("order.Should().NotBe(new Order(7, \"open\"))", () => order.Should().NotBe(new Order(7, "open")));
        observe.Check("order.Should().NotBe(new Order(8, \"open\"))", () => order.Should().NotBe(new Order(8, "open")));
    }

    [Case("Be and NotBe with null on either side")]
    public static void Be_with_null(Observations observe)
    {
        var order = new Order(7, "open");
        Order? none = null;

        observe.Check("none.Should().Be(null)", () => none.Should().Be(null));
        observe.Check("order.Should().Be(null!)", () => order.Should().Be(null!));
        observe.Check("none.Should().Be(order)", () => none.Should().Be(order));
        observe.Check("none.Should().NotBe(null)", () => none.Should().NotBe(null));
        observe.Check("order.Should().NotBe(null!)", () => order.Should().NotBe(null!));
    }

    [Case("Be on a value type")]
    public static void Be_on_a_value_type(Observations observe)
    {
        var point = new Point(1, 2);

        observe.Check("point.Should().Be(new Point(1, 2))", () => point.Should().Be(new Point(1, 2)));
        observe.Check("point.Should().Be(new Point(2, 1))", () => point.Should().Be(new Point(2, 1)));
        observe.Check("point.Should().NotBe(new Point(2, 1))", () => point.Should().NotBe(new Point(2, 1)));
    }

    [Case("BeNull and NotBeNull")]
    public static void BeNull_and_NotBeNull(Observations observe)
    {
        var order = new Order(7, "open");
        Order? none = null;

        observe.Check("none.Should().BeNull()", () => none.Should().BeNull());
        observe.Check("order.Should().BeNull()", () => order.Should().BeNull());
        observe.Check("none.Should().NotBeNull()", () => none.Should().NotBeNull());
        observe.Check("order.Should().NotBeNull()", () => order.Should().NotBeNull());
    }

    [Case("BeSameAs and NotBeSameAs compare references")]
    public static void BeSameAs_compares_references(Observations observe)
    {
        var order = new Order(7, "open");
        var same = order;
        var copy = order with { };

        observe.Check("order.Should().BeSameAs(same)", () => order.Should().BeSameAs(same));
        observe.Check("order.Should().BeSameAs(copy)", () => order.Should().BeSameAs(copy));
        observe.Check("order.Should().NotBeSameAs(copy)", () => order.Should().NotBeSameAs(copy));
        observe.Check("order.Should().NotBeSameAs(same)", () => order.Should().NotBeSameAs(same));
    }

    [Case("BeSameAs and NotBeSameAs with null")]
    public static void BeSameAs_with_null(Observations observe)
    {
        var order = new Order(7, "open");
        Order? none = null;

        observe.Check("none.Should().BeSameAs(null)", () => none.Should().BeSameAs(null));
        observe.Check("order.Should().BeSameAs(null!)", () => order.Should().BeSameAs(null!));
        observe.Check("none.Should().NotBeSameAs(null)", () => none.Should().NotBeSameAs(null));
        observe.Check("none.Should().NotBeSameAs(order)", () => none.Should().NotBeSameAs(order));
    }

    [Case("BeSameAs on a value type")]
    public static void BeSameAs_on_a_value_type(Observations observe)
    {
        var point = new Point(1, 2);

        observe.Check("point.Should().BeSameAs(point)", () => point.Should().BeSameAs(point));
        observe.Check("point.Should().NotBeSameAs(point)", () => point.Should().NotBeSameAs(point));
    }

    [Case("BeOfType passes for the exact type only")]
    public static void BeOfType(Observations observe)
    {
        object order = new Order(7, "open");
        object rush = new RushOrder(8, "open");
        object? none = null;

        observe.Check("order.Should().BeOfType<Order>()", () => order.Should().BeOfType<Order>());
        observe.Check("rush.Should().BeOfType<Order>()", () => rush.Should().BeOfType<Order>());
        observe.Check("order.Should().BeOfType<RushOrder>()", () => order.Should().BeOfType<RushOrder>());
        observe.Check("none.Should().BeOfType<Order>()", () => none.Should().BeOfType<Order>());
        observe.Value("rush.Should().BeOfType<RushOrder>().Which.Id", () => rush.Should().BeOfType<RushOrder>().Which.Id);
    }

    [Case("BeAssignableTo passes for a base type and an interface")]
    public static void BeAssignableTo(Observations observe)
    {
        object rush = new RushOrder(8, "open");
        object? none = null;

        observe.Check("rush.Should().BeAssignableTo<Order>()", () => rush.Should().BeAssignableTo<Order>());
        observe.Check("rush.Should().BeAssignableTo<IEquatable<Order>>()", () => rush.Should().BeAssignableTo<IEquatable<Order>>());
        observe.Check("rush.Should().BeAssignableTo<string>()", () => rush.Should().BeAssignableTo<string>());
        observe.Check("none.Should().BeAssignableTo<Order>()", () => none.Should().BeAssignableTo<Order>());
        observe.Value("rush.Should().BeAssignableTo<Order>().Which.State", () => rush.Should().BeAssignableTo<Order>().Which.State);
    }
}
