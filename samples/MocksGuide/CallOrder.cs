using VerificationGlue.Mocks;
using Xunit;
using static VerificationGlue.VerifySyntax;

namespace MocksGuide;

public class CallOrder
{
    [Fact]
    public void Persist_then_notify()
    {
        #region mocks-in-order
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        var order = new Order(7);

        new OrderService(orders, notifier).Place(order);

        Received.InOrder(() =>
        {
            orders.Save(order);
            notifier.Notify(7);
        });
        #endregion
    }

    [Fact]
    public void Reversed_calls_fail()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        var order = new Order(7);
        new OrderService(orders, notifier).Place(order);

        var error = Assert.Throws<ReceivedCallsException>(() =>
            #region mocks-in-order-reversed
            Received.InOrder(() =>
            {
                notifier.Notify(7);
                orders.Save(order);
            })
            #endregion
        );

        Verify(error.Message == """
            Expected these calls in this order:
              1. MocksGuide_INotifier_Mock.Notify(7)
              2. MocksGuide_IOrders_Mock.Save(Order { Id = 7 })
            Received the calls that match them in this order:
              1. MocksGuide_IOrders_Mock.Save(Order { Id = 7 })
              2. MocksGuide_INotifier_Mock.Notify(7)
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Repeated_calls()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();

        #region mocks-in-order-repeated
        var service = new OrderService(orders, notifier);
        service.Place(new Order(1));
        service.Place(new Order(1));

        Received.InOrder(() =>
        {
            orders.Save(new Order(1));
            notifier.Notify(1);
            orders.Save(new Order(1));
            notifier.Notify(1);
        });
        #endregion

        Assert.Throws<ReceivedCallsException>(() => Received.InOrder(() =>
        {
            orders.Save(new Order(1));
            notifier.Notify(1);
        }));
    }

    [Fact]
    public void Matchers_and_unrelated_calls()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();

        #region mocks-in-order-matchers
        orders.Find(7);
        new OrderService(orders, notifier).Place(new Order(7));
        notifier.Notify(99);

        Received.InOrder(() =>
        {
            orders.Save(Arg.Is<Order>(o => o.Id == 7));
            notifier.Notify(Arg.Is<int>(id => id < 10));
        });
        #endregion
    }
}
