// case: mocks-behaviour-0013
// layer: behaviour
// origin: mocks.md, Phase 3: Received.InOrder, and Order of calls across mocks
// expect: pass

namespace VerificationGlue.Mocks.Specs.Behaviour;

public class InOrder
{
    private const string Orders = "VerificationGlue_Mocks_Specs_Behaviour_IOrders_Mock";
    private const string Notifier = "VerificationGlue_Mocks_Specs_Behaviour_INotifier_Mock";

    private sealed class OrderService(IOrders orders, INotifier notifier)
    {
        public void Place(Order order)
        {
            orders.Save(order);
            notifier.Notify(order.Id);
        }

        public void PlaceNotifyingFirst(Order order)
        {
            notifier.Notify(order.Id);
            orders.Save(order);
        }
    }

    [VerifyTest]
    public void Persist_then_notify_passes()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        var order = new Order(7);

        new OrderService(orders, notifier).Place(order);

        Received.InOrder(() =>
        {
            orders.Save(order);
            notifier.Notify(7);
        });
    }

    [VerifyTest]
    public void Notify_then_persist_fails_with_the_expected_sequence_and_the_calls_received()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        var order = new Order(7);

        new OrderService(orders, notifier).PlaceNotifyingFirst(order);

        var error = Assert.Throws<ReceivedCallsException>(() => Received.InOrder(() =>
        {
            orders.Save(order);
            notifier.Notify(7);
        }));
        Assert.Equal(
            $"""
            Expected these calls in this order:
              1. {Orders}.Save(Order {"{"} Id = 7 {"}"})
              2. {Notifier}.Notify(7)
            Received the calls that match them in this order:
              1. {Notifier}.Notify(7)
              2. {Orders}.Save(Order {"{"} Id = 7 {"}"})
            """.ReplaceLineEndings("\n"),
            error.Message);
    }

    [VerifyTest]
    public void A_missing_call_fails_and_lists_the_calls_that_were_received()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        orders.Save(new Order(7));

        var none = Assert.Throws<ReceivedCallsException>(() => Received.InOrder(() => notifier.Notify(7)));
        var one = Assert.Throws<ReceivedCallsException>(() => Received.InOrder(() =>
        {
            orders.Save(new Order(7));
            notifier.Notify(7);
        }));

        Assert.Equal($"Expected these calls in this order:\n  1. {Notifier}.Notify(7)\nReceived none of these calls.", none.Message);
        Assert.EndsWith($"Received the calls that match them in this order:\n  1. {Orders}.Save(Order {{ Id = 7 }})", one.Message);
    }

    [VerifyTest]
    public void The_calls_in_the_block_are_not_recorded()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        new OrderService(orders, notifier).Place(new Order(7));

        Received.InOrder(() =>
        {
            orders.Save(new Order(7));
            notifier.Notify(7);
        });

        orders.Received(1).Save(new Order(7));
        notifier.Received(1).Notify(7);
    }

    [VerifyTest]
    public void A_repeated_call_must_appear_in_the_block_as_often_as_it_was_received()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        var order = new Order(7);
        orders.Save(order);
        orders.Save(order);
        notifier.Notify(7);

        Received.InOrder(() =>
        {
            orders.Save(order);
            orders.Save(order);
            notifier.Notify(7);
        });
        var error = Assert.Throws<ReceivedCallsException>(() => Received.InOrder(() =>
        {
            orders.Save(order);
            notifier.Notify(7);
        }));

        Assert.EndsWith(
            $"""
            Received the calls that match them in this order:
              1. {Orders}.Save(Order {"{"} Id = 7 {"}"})
              2. {Orders}.Save(Order {"{"} Id = 7 {"}"})
              3. {Notifier}.Notify(7)
            """.ReplaceLineEndings("\n"),
            error.Message);
    }

    [VerifyTest]
    public void A_repeated_notification_after_the_save_fails_when_the_block_expects_one()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        notifier.Notify(7);
        orders.Save(new Order(7));
        notifier.Notify(7);

        Assert.Throws<ReceivedCallsException>(() => Received.InOrder(() =>
        {
            orders.Save(new Order(7));
            notifier.Notify(7);
        }));
        Received.InOrder(() =>
        {
            notifier.Notify(7);
            orders.Save(new Order(7));
            notifier.Notify(7);
        });
    }

    [VerifyTest]
    public void Argument_matchers_select_the_calls_that_are_compared()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        new OrderService(orders, notifier).Place(new Order(7));

        Received.InOrder(() =>
        {
            orders.Save(Arg.Any<Order>());
            notifier.Notify(Arg.Is<int>(id => id > 0));
        });
        var error = Assert.Throws<ReceivedCallsException>(() => Received.InOrder(() =>
        {
            orders.Save(Arg.Is<Order>(o => o.Id == 8));
            notifier.Notify(Arg.Any<int>());
        }));

        Assert.Equal(
            $"""
            Expected these calls in this order:
              1. {Orders}.Save(Arg.Is<Order>(predicate))
              2. {Notifier}.Notify(Arg.Any<Int32>())
            Received the calls that match them in this order:
              1. {Notifier}.Notify(7)
            """.ReplaceLineEndings("\n"),
            error.Message);
    }

    [VerifyTest]
    public void A_matcher_compares_only_the_calls_it_matches()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        var service = new OrderService(orders, notifier);
        service.Place(new Order(1));
        service.PlaceNotifyingFirst(new Order(2));

        Received.InOrder(() =>
        {
            orders.Save(Arg.Is<Order>(o => o.Id == 1));
            notifier.Notify(1);
        });
        Received.InOrder(() =>
        {
            notifier.Notify(2);
            orders.Save(Arg.Is<Order>(o => o.Id == 2));
        });
    }

    [VerifyTest]
    public void Unrelated_calls_to_the_same_mocks_and_to_other_mocks_are_ignored()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        var otherNotifier = Mock.Of<INotifier>();
        var audit = Mock.Of<ICalculator>();

        notifier.Notify(1);
        otherNotifier.Notify(7);
        orders.Find(7);
        orders.Save(new Order(7));
        audit.Reset();
        otherNotifier.Notify(7);
        orders.Find(8);
        _ = orders.Count;
        notifier.Notify(7);
        notifier.Notify(2);

        Received.InOrder(() =>
        {
            orders.Save(new Order(7));
            notifier.Notify(7);
        });
    }

    [VerifyTest]
    public void Two_mocks_of_one_type_are_told_apart_in_the_message()
    {
        var first = Mock.Of<INotifier>();
        var second = Mock.Of<INotifier>();
        second.Notify(1);
        first.Notify(1);

        var error = Assert.Throws<ReceivedCallsException>(() => Received.InOrder(() =>
        {
            first.Notify(1);
            second.Notify(1);
        }));

        Assert.Equal(
            $"""
            Expected these calls in this order:
              1. {Notifier}#1.Notify(1)
              2. {Notifier}#2.Notify(1)
            Received the calls that match them in this order:
              1. {Notifier}#2.Notify(1)
              2. {Notifier}#1.Notify(1)
            """.ReplaceLineEndings("\n"),
            error.Message);
    }

    [VerifyTest]
    public void A_property_read_in_the_block_is_answered_and_is_not_an_expected_call()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        orders.Count.Returns(3);
        orders.Save(new Order(3));
        notifier.Notify(orders.Count);

        Received.InOrder(() =>
        {
            orders.Save(new Order(3));
            notifier.Notify(orders.Count);
        });
        _ = orders.Received(1).Count;
    }

    [VerifyTest]
    public void A_recursive_mock_read_in_the_block_is_the_one_the_code_received()
    {
        var calc = Mock.Of<ICalculator>();
        var notifier = Mock.Of<INotifier>();
        calc.History.Find(1);
        notifier.Notify(1);

        Received.InOrder(() =>
        {
            calc.History.Find(1);
            notifier.Notify(1);
        });
    }

    [VerifyTest]
    public void An_async_block_checks_awaited_calls()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        orders.Save(new Order(7));
        notifier.NotifyAsync(7).Wait();

        Received.InOrder(async () =>
        {
            orders.Save(new Order(7));
            await notifier.NotifyAsync(7);
        });
        Assert.Throws<ReceivedCallsException>(() => Received.InOrder(async () =>
        {
            await notifier.NotifyAsync(7);
            orders.Save(new Order(7));
        }));
    }

    [VerifyTest]
    public void A_call_a_callback_makes_comes_after_the_call_that_ran_it()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        orders.When(o => o.Save(Arg.Any<Order>())).Do(info => notifier.Notify(info.ArgAt<Order>(0).Id));

        orders.Save(new Order(7));

        Received.InOrder(() =>
        {
            orders.Save(new Order(7));
            notifier.Notify(7);
        });
    }

    [VerifyTest]
    public async Task Calls_on_other_threads_keep_the_order_the_awaits_give_them()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();

        await Task.Run(() => orders.Save(new Order(7)));
        await Task.Run(() => notifier.Notify(7));

        Received.InOrder(() =>
        {
            orders.Save(new Order(7));
            notifier.Notify(7);
        });
    }

    [VerifyTest]
    public async Task Each_parallel_flow_keeps_its_own_order_on_shared_mocks()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        var service = new OrderService(orders, notifier);

        await Task.WhenAll(Enumerable.Range(1, 200).Select(id => Task.Run(() => service.Place(new Order(id)))));

        for (var id = 1; id <= 200; id++)
        {
            Received.InOrder(() =>
            {
                orders.Save(new Order(id));
                notifier.Notify(id);
            });
        }
    }

    [VerifyTest]
    public void Independent_checks_in_parallel_do_not_see_each_others_calls()
    {
        var failures = 0;

        Parallel.For(0, 200, i =>
        {
            var orders = Mock.Of<IOrders>();
            var notifier = Mock.Of<INotifier>();
            var service = new OrderService(orders, notifier);
            if (i % 2 == 0)
            {
                service.Place(new Order(7));
            }
            else
            {
                service.PlaceNotifyingFirst(new Order(7));
            }

            try
            {
                Received.InOrder(() =>
                {
                    orders.Save(new Order(7));
                    notifier.Notify(7);
                });
            }
            catch (ReceivedCallsException)
            {
                Interlocked.Increment(ref failures);
            }
        });

        Assert.Equal(100, failures);
    }

    [VerifyTest]
    public void A_block_with_no_mock_call_passes()
    {
        Received.InOrder(() => { });
    }

    [VerifyTest]
    public void Calls_cleared_with_ClearReceivedCalls_are_not_compared()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();
        notifier.Notify(7);
        notifier.ClearReceivedCalls();
        orders.Save(new Order(7));
        notifier.Notify(7);

        Received.InOrder(() =>
        {
            orders.Save(new Order(7));
            notifier.Notify(7);
        });
    }

    [VerifyTest]
    public void A_misuse_in_the_block_ends_the_block()
    {
        var orders = Mock.Of<IOrders>();
        var notifier = Mock.Of<INotifier>();

        Assert.Throws<ArgumentOutOfRangeException>(() => Received.InOrder(() => notifier.Received(-1).Notify(7)));
        orders.Save(new Order(7));
        notifier.Notify(7);

        orders.Received(1).Save(new Order(7));
        notifier.Received(1).Notify(7);
    }
}
